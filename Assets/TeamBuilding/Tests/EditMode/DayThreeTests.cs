using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class DayThreeTests
    {
        private const string Player = "player";
        private static SocialGraph NewGraph() => new SocialGraph(Player, TeamBuildingCast.CoreCast());
        private static void SetAll(SocialGraph g, RelationshipValues v) { foreach (var n in g.Npcs) g.Set(n.Id, Player, v); }
        private static VoteResult Vote(SocialGraph g, string accused) =>
            VoteRules.Cast(g, accused, null, DayThreeContent.OwnSuspicion, new SocialTuning());

        [Test]
        public void TheShipComesEarlyAfterTheRadioAndStopsForAnySignal()
        {
            var t = new SocialTuning();
            Assert.That(ShipArrival.ArrivesAt(true, t), Is.LessThan(ShipArrival.ArrivesAt(false, t)));
            Assert.That(ShipArrival.Stops(false, false, false), Is.False);
            Assert.That(ShipArrival.Stops(false, true, false), Is.True);
            Assert.That(ShipArrival.Stops(false, false, true), Is.True);
            Assert.That(ShipArrival.Stops(true, false, false), Is.True);
            var g = NewGraph();
            var before = g.TowardPlayer("sam");
            ShipArrival.Missed(g, t);
            Assert.That(g.TowardPlayer("sam").Anger - before.Anger, Is.EqualTo(t.ShipMissedAnger).Within(0.01f));
        }

        [Test]
        public void RespectOrFearMakesNpcsVoteWithThePlayer()
        {
            var g = NewGraph();
            SetAll(g, new RelationshipValues(50, 50, 10, 20));
            g.Set("sam", Player, new RelationshipValues(50, 70, 0, 0));
            g.Set("priya", Player, new RelationshipValues(50, 20, 70, 0));
            var vote = Vote(g, "alex");
            Assert.That(vote.Ballots.Single(b => b.NpcId == "sam").Reason, Is.EqualTo(VoteReason.FollowsRespect));
            Assert.That(vote.Ballots.Single(b => b.NpcId == "priya").Reason, Is.EqualTo(VoteReason.FollowsFear));
            Assert.That(vote.Ballots.Single(b => b.NpcId == "morgan").ForId, Is.EqualTo("sam"), "Morgan's own suspect");
            Assert.That(vote.Tally["alex"], Is.EqualTo(3));
            Assert.That(vote.StaysBehind, Is.EqualTo("alex"));
        }

        [Test]
        public void TheAccusedNeverFollowsAndNobodyVotesForThemselves()
        {
            var g = NewGraph();
            SetAll(g, new RelationshipValues(50, 90, 90, 0));
            var vote = Vote(g, "morgan");
            var morgan = vote.Ballots.Single(b => b.NpcId == "morgan");
            Assert.That(morgan.Reason, Is.EqualTo(VoteReason.OwnSuspicion));
            Assert.That(morgan.ForId, Is.EqualTo("sam"));
            Assert.That(vote.Ballots.All(b => b.ForId != b.NpcId));
        }

        [Test]
        public void OwnSuspicionFollowsTheAuthoredRulesAndEvidence()
        {
            var g = NewGraph();
            Assert.That(DayThreeContent.OwnSuspicion(g, "sam"), Is.EqualTo("morgan"));
            Assert.That(DayThreeContent.OwnSuspicion(g, "morgan"), Is.EqualTo("sam"));
            Assert.That(DayThreeContent.OwnSuspicion(g, "priya"), Is.Null);
            Assert.That(DayThreeContent.OwnSuspicion(g, "alex"), Is.EqualTo("morgan"));
            g.MarkKnowsPlayerSecret("morgan");
            Assert.That(DayThreeContent.OwnSuspicion(g, "morgan"), Is.EqualTo(Player));
            g.MarkEvidenceShown("priya", Evidence.SamsPhoto);
            Assert.That(DayThreeContent.OwnSuspicion(g, "priya"), Is.EqualTo("alex"));
            g.MarkEvidenceShown("alex", Evidence.Multitool);
            Assert.That(DayThreeContent.OwnSuspicion(g, "alex"), Is.EqualTo("morgan"), "Alex never suspects himself");
        }

        [Test]
        public void ATieGoesToThePlayersPick()
        {
            var g = NewGraph();
            SetAll(g, new RelationshipValues(50, 50, 10, 20));
            // Player: alex (1). Sam -> morgan, Morgan -> sam, Alex -> morgan, Priya abstains: morgan 2, alex 1, sam 1.
            Assert.That(Vote(g, "alex").StaysBehind, Is.EqualTo("morgan"));
            g.Set("priya", Player, new RelationshipValues(50, 70, 0, 0));
            // Priya follows: alex 2, morgan 2 -> the player's pick wins.
            Assert.That(Vote(g, "alex").StaysBehind, Is.EqualTo("alex"));
        }

        [Test]
        public void KnowingThePlayersSecretWithLowTrustGetsThePlayerVotedOff()
        {
            var g = NewGraph();
            SetAll(g, new RelationshipValues(30, 30, 10, 40));
            foreach (var id in new[] { "morgan", "sam", "alex" }) g.MarkKnowsPlayerSecret(id);
            Assert.That(DayThreeContent.OwnSuspicion(g, "sam"), Is.EqualTo(Player));
            var vote = Vote(g, "priya");
            Assert.That(vote.StaysBehind, Is.EqualTo(Player));
            Assert.That(EndingResolver.AfterVote(g, vote, DayThreeContent.CulpritId, null).Ending, Is.EqualTo(Ending.VotedOff));
            g.Set("sam", Player, new RelationshipValues(60, 30, 10, 40));
            Assert.That(DayThreeContent.OwnSuspicion(g, "sam"), Is.EqualTo("morgan"), "trusts the player enough");
        }

        [Test]
        public void DebugPresetsCoverEveryEnding()
        {
            Assert.That(DayThreeContent.Presets().Select(p => p.ExpectedWhenAccusingCulprit).Distinct(),
                Is.EquivalentTo(System.Enum.GetValues(typeof(Ending))));
        }

        [Test]
        public void EveryDayThreePresetReachesItsEndingWhenAlexIsAccused()
        {
            foreach (var preset in DayThreeContent.Presets())
            {
                var g = NewGraph();
                preset.Apply(g, new EvidenceInventory(), Evidence.All());
                var t = new SocialTuning();
                if (!ShipArrival.Stops(preset.RadioCalled, preset.SignFinished, false)) ShipArrival.Missed(g, t);
                var result = EndingResolver.BeforeVote(g, DayThreeContent.RivalId, t)
                             ?? EndingResolver.AfterVote(g, Vote(g, DayThreeContent.CulpritId), DayThreeContent.CulpritId, t);
                Assert.That(result.Ending, Is.EqualTo(preset.ExpectedWhenAccusingCulprit), preset.Preset.Id);
            }
        }

        [Test]
        public void EveryEndingHasTextAndEveryNpcHasLines()
        {
            foreach (Ending e in System.Enum.GetValues(typeof(Ending)))
            {
                Assert.That(DayThreeContent.EndingTitle(e), Is.Not.Empty);
                Assert.That(DayThreeContent.EndingText(e), Is.Not.Empty);
            }
            foreach (var npc in TeamBuildingCast.CoreCast())
            {
                Assert.That(DayThreeContent.AccusedLine(npc.Id), Is.Not.Empty);
                foreach (VoteReason r in System.Enum.GetValues(typeof(VoteReason)))
                    Assert.That(DayThreeContent.VoteLine(npc.Id, r), Is.Not.Empty);
            }
            Assert.DoesNotThrow(() => new BeatScheduler(DayThreeContent.MorningBeats().Concat(IslandTalkContent.PhoneBeats(3))));
            Assert.That(IslandTalkContent.Conversations(3).Count, Is.EqualTo(3));
        }
    }
}
