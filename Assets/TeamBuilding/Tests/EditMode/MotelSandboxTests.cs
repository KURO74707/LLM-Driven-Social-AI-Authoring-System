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
            SandboxRules.FindClue(s, "crate_label");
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
        public void TwoPushersClearTheDoorButTheLotNeedsThree()
        {
            var t = new SandboxTuning();
            float Avg(int pushers, float moved)
            {
                float sum = 0; int n = 0;
                for (float x = 0; x < t.PushCycle * 4; x += .05f, n++) sum += SandboxRules.CrateSpeed(t, pushers, 0, x, moved);
                return sum / n;
            }
            Assert.Greater(Avg(2, 0f), .05f, "two can shift it off the door");
            Assert.AreEqual(0f, Avg(2, t.DoorClearDistance + .5f), .01f, "two only rock it on the lot");
            Assert.Greater(Avg(3, t.DoorClearDistance + .5f), .3f, "three roll it across");
        }

        [Test]
        public void HelpersTireAndAnnoyedHelpersWalkOff()
        {
            var s = new SandboxState();
            var t = s.Tuning;
            var mae = s.Mind(MotelCast.Mae);
            mae.Will = 90;
            Assert.AreEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Mae).Kind);
            bool stopped = false;
            for (float x = 0; x < t.HelperStamina + 1 && !stopped; x += .5f) stopped = SandboxRules.TickHelper(s, MotelCast.Mae, true, .5f);
            Assert.IsTrue(stopped);
            Assert.Less(mae.Will, t.HelpThreshold, "tired helper needs asking back");
            Assert.AreNotEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Mae).Kind);
            Assert.IsTrue(mae.Tired);
            SandboxRules.ApplyPlayerTurn(s, MotelCast.Mae, new NpcVerdict { Reply = "Fine, one more go.", HelpChange = 3 }, Channel.Aloud);
            Assert.IsFalse(mae.Tired);
            Assert.AreEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Mae).Kind, "a friendly ask brings her back");
            mae.AngerAt[MotelCast.Player] = t.HelpQuitAnger;
            Assert.AreNotEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Mae).Kind, "annoyed with you: walks off");

            var bram = s.Mind(MotelCast.Bram);
            bram.Will = 90;
            for (float x = 0; x <= t.HelperStamina; x += .5f) SandboxRules.TickHelper(s, MotelCast.Bram, true, .5f);
            Assert.AreNotEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Bram).Kind, "Bram rests");
            s.Now += t.BramRestSeconds + .1f;
            Assert.AreEqual(IntentKind.Help, SandboxRules.Decide(s, MotelCast.Bram).Kind, "and goes back on his own");
        }

        [Test]
        public void RepeatedRepliesAreCaught()
        {
            var recent = new[] { "Otto went to town, if you must know.", "Ask Bram. That's his whole job." };
            Assert.IsTrue(SandboxText.IsRepeat("(offline) Otto went to town, if you must know!", recent));
            Assert.IsTrue(SandboxText.IsRepeat("Otto went into town, if you really must know.", recent));
            Assert.IsFalse(SandboxText.IsRepeat("Otto? He left before you got here. Why?", recent));
            // Codex playtest 9935071: these two slipped past the first version.
            Assert.IsTrue(SandboxText.IsRepeat("Otto left for town - can't say where else. The crate... Bram says it's heavy enough two people can barely move it.",
                new[] { "Otto drove to town last night - can't say where else. The crate... Bram says it won't budge with one person." }));
            Assert.IsFalse(SandboxText.IsRepeat("Mae was just telling me to hurry, she's sealing that pit before night falls.",
                new[] { "Otto drove to town last night - can't say where else. The crate... Bram says it won't budge with one person." }));
            Assert.IsFalse(SandboxText.IsRepeat("Fine.", new[] { "Fine, whatever." }));
        }

        [Test]
        public void CratePushesInBurstsAndOpensAfterSabotage()
        {
            var t = new SandboxTuning();
            // One and two pushers shove, then pause; three never pause.
            Assert.Greater(SandboxRules.CrateSpeed(t, 1, 0, 0f), 0f);
            Assert.Less(SandboxRules.CrateSpeed(t, 1, 0, t.PushBurstOne + .1f), 0f); // settles back: alone gets nowhere
            Assert.AreEqual(0f, SandboxRules.CrateSpeed(t, 2, 0, t.PushBurstTwo + .1f));
            Assert.AreEqual(t.CratePushSpeedMore, SandboxRules.CrateSpeed(t, 3, 0, t.PushBurstTwo + .1f));
            // Average speed rises a lot with each extra person.
            float Avg(int n) { float sum = 0; for (int i = 0; i < 450; i++) sum += SandboxRules.CrateSpeed(t, n, 0, i * .01f); return sum / 450; }
            Assert.AreEqual(0f, Avg(1), .002f);
            Assert.Greater(Avg(2), .05f);
            Assert.Greater(Avg(3), Avg(2) * 3);
            Assert.Less(SandboxRules.CrateSpeed(t, 1, 1, 0f), 0f);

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
