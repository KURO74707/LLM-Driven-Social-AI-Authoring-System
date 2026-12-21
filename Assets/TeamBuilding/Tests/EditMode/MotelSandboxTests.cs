using System.Linq;
using NUnit.Framework;
using TeamBuilding.Social.Sandbox;

namespace TeamBuilding.Social.Tests
{
    public sealed class MotelSandboxTests
    {
        [Test]
        public void SecretsStayHiddenWithoutTrustOrEvidence()
        {
            var s = new SandboxState();
            Assert.IsFalse(SandboxRules.CanShare(MotelCast.Secret("juno_cash_rooms"), s));
            var v = new NpcVerdict { Reply = "Fine, I rent rooms for cash.", AdmitsSecret = true };
            var o = SandboxRules.ApplyPlayerTurn(s, MotelCast.Juno, v, Channel.Aloud);
            Assert.IsEmpty(o.Revealed);
            Assert.IsFalse(s.FoundSecrets.Contains("juno_cash_rooms"));
        }

        [Test]
        public void EvidenceUnlocksAConfession()
        {
            var s = new SandboxState();
            SandboxRules.FindClue(s, "receipt_book");
            Assert.IsTrue(SandboxRules.CanShare(MotelCast.Secret("juno_cash_rooms"), s));
            var o = SandboxRules.ApplyPlayerTurn(s, MotelCast.Juno, new NpcVerdict { Reply = "Okay. Cash rooms.", AdmitsSecret = true }, Channel.Whisper);
            CollectionAssert.AreEqual(new[] { "juno_cash_rooms" }, o.Revealed);
        }

        [Test]
        public void OttoInCrateNeedsTheFightFirst()
        {
            var s = new SandboxState();
            SandboxRules.FindClue(s, "crate_smell");
            Assert.IsFalse(SandboxRules.CanShare(MotelCast.Secret(MotelCast.OttoInCrate), s));
            SandboxRules.Reveal(s, "rook_fight");
            Assert.IsTrue(SandboxRules.CanShare(MotelCast.Secret(MotelCast.OttoInCrate), s));
        }

        [Test]
        public void DeltasAreClampedAndTargeted()
        {
            var s = new SandboxState();
            float before = s.Mind(MotelCast.Rook).Trust;
            SandboxRules.ApplyPlayerTurn(s, MotelCast.Rook, new NpcVerdict { TrustChange = -100, AngerChange = 100, AngerAt = "player" }, Channel.Aloud);
            Assert.AreEqual(before - s.Tuning.MaxDeltaPerTurn, s.Mind(MotelCast.Rook).Trust, .01f);
            Assert.AreEqual(s.Tuning.MaxDeltaPerTurn, s.Mind(MotelCast.Rook).Anger(MotelCast.Player), .01f);
        }

        [Test]
        public void NumbersFollowTheirRules()
        {
            var s = new SandboxState();
            Assert.IsTrue(s.HasNumber(MotelCast.Juno));
            Assert.IsFalse(s.HasNumber(MotelCast.Mae));
            SandboxRules.FindClue(s, "mae_card");
            Assert.IsTrue(s.HasNumber(MotelCast.Mae));
            s.Mind(MotelCast.Bram).Trust = 70;
            var o = SandboxRules.ApplyPlayerTurn(s, MotelCast.Bram, new NpcVerdict { Reply = "Here." }, Channel.Aloud);
            Assert.IsTrue(o.GaveNumber);
            Assert.IsFalse(SandboxRules.WillGiveNumber(s, MotelCast.Rook, true));
        }

        [Test]
        public void IntentsEscalateWithAnger()
        {
            var s = new SandboxState();
            var mae = s.Mind(MotelCast.Mae);
            Assert.AreEqual(IntentKind.Routine, SandboxRules.Decide(s, MotelCast.Mae).Kind);
            mae.Will = 80;
            Assert.AreEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Mae).Kind);
            mae.AngerAt[MotelCast.Juno] = 60;
            Assert.AreEqual(IntentKind.Argue, SandboxRules.Decide(s, MotelCast.Mae).Kind);
            mae.AngerAt[MotelCast.Juno] = 80;
            var shove = SandboxRules.Decide(s, MotelCast.Mae);
            Assert.AreEqual(IntentKind.Shove, shove.Kind);
            Assert.AreEqual(MotelCast.Juno, shove.Target);
            mae.AngerAt[MotelCast.Bram] = 90;
            Assert.AreEqual(IntentKind.Sabotage, SandboxRules.Decide(s, MotelCast.Mae).Kind);
        }

        [Test]
        public void CrateNeedsTwoPushersAndOpensAfterSabotage()
        {
            var t = new SandboxTuning();
            Assert.AreEqual(0f, SandboxRules.CrateSpeed(t, 1, 0));
            Assert.Greater(SandboxRules.CrateSpeed(t, 2, 0), 0f);
            Assert.Greater(SandboxRules.CrateSpeed(t, 3, 0), SandboxRules.CrateSpeed(t, 2, 0));
            Assert.Less(SandboxRules.CrateSpeed(t, 1, 1), 0f);

            var s = new SandboxState(t);
            for (int i = 0; i < t.CrateDamageToOpen - 1; i++) Assert.IsFalse(SandboxRules.DamageCrate(s, MotelCast.Juno));
            Assert.IsTrue(SandboxRules.DamageCrate(s, MotelCast.Juno));
            Assert.IsTrue(s.FoundSecrets.Contains(MotelCast.OttoInCrate));
        }

        [Test]
        public void ParsesModelJsonWithNoise()
        {
            var v = NpcVerdict.Parse("Sure! {\"reply\":\"Hi.\",\"trust_change\":3,\"anger_change\":0,\"anger_at\":\"none\",\"help_change\":2,\"admits_secret\":false,\"gives_number\":true} ok");
            Assert.AreEqual("Hi.", v.Reply);
            Assert.AreEqual(3, v.TrustChange);
            Assert.IsTrue(v.GivesNumber);
        }

        [Test]
        public void PromptsNeverLeakHiddenTruth()
        {
            var s = new SandboxState();
            string p = SandboxPrompts.NpcSystem(s, MotelCast.Rook, "standing by room 4");
            Assert.IsFalse(p.Contains("hit his head"));
            Assert.IsTrue(p.Contains(MotelCast.Secret("rook_fight").Cover));
            Assert.LessOrEqual(SandboxText.Clip(new string('a', 50) + " " + new string('b', 200), 160).Length, 161);
        }

        [Test]
        public void ShoveAngersVictimAndWitnesses()
        {
            var s = new SandboxState();
            SandboxRules.ApplyShove(s, MotelCast.Rook, MotelCast.Bram, new[] { MotelCast.Mae });
            Assert.Greater(s.Mind(MotelCast.Bram).Anger(MotelCast.Rook), 0f);
            Assert.Greater(s.Mind(MotelCast.Mae).Anger(MotelCast.Rook), 10f);
            Assert.IsTrue(s.Events.Any(e => e.Text.Contains("shoved")));
        }
    }
}
