using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class SocialRulesTests
    {
        private static readonly SocialTuning Tuning = new SocialTuning();

        [Test]
        public void CourageConvertsFearIntoAnger()
        {
            var brave = new PersonalityTraits(3, 5, 3, 3);
            var timid = new PersonalityTraits(3, 1, 3, 3);
            var threat = new SocialDelta(0, 0, 10, 0);

            var braveResult = SocialRules.ScaleForTraits(threat, brave, false, Tuning);
            var timidResult = SocialRules.ScaleForTraits(threat, timid, false, Tuning);

            Assert.That(timidResult.Fear, Is.EqualTo(25).Within(0.01f));
            Assert.That(timidResult.Anger, Is.EqualTo(0).Within(0.01f));
            Assert.That(braveResult.Fear, Is.LessThan(timidResult.Fear));
            Assert.That(braveResult.Anger, Is.GreaterThan(0));
        }

        [Test]
        public void PrideAmplifiesOnlyPublicHumiliationAndPraise()
        {
            var proud = new PersonalityTraits(5, 3, 3, 3);
            var insult = new SocialDelta(0, 4, 0, 4);

            var privately = SocialRules.ScaleForTraits(insult, proud, false, Tuning);
            var publicly = SocialRules.ScaleForTraits(insult, proud, true, Tuning);

            Assert.That(publicly.Anger, Is.EqualTo(privately.Anger * 2).Within(0.01f));
            Assert.That(publicly.Respect, Is.EqualTo(privately.Respect * 2).Within(0.01f));
        }

        [Test]
        public void ScaledDeltasAreCapped()
        {
            var result = SocialRules.ScaleForTraits(new SocialDelta(100, -100, 0, 0), PersonalityTraits.Average, false, Tuning);
            Assert.That(result.Trust, Is.EqualTo(Tuning.MaxChangePerEvent));
            Assert.That(result.Respect, Is.EqualTo(-Tuning.MaxChangePerEvent));
        }

        [Test]
        public void EveningFearDecayTurnsFearIntoAnger()
        {
            var graph = new SocialGraph(TeamBuildingCast.PlayerId, TeamBuildingCast.CoreCast());
            graph.Set("sam", "player", new RelationshipValues(50, 50, 90, 10));

            SocialRules.ApplyEveningFearDecay(graph, Tuning);

            var v = graph.TowardPlayer("sam");
            Assert.That(v.Fear, Is.EqualTo(80).Within(0.01f));
            Assert.That(v.Anger, Is.EqualTo(20).Within(0.01f));
        }

        [Test]
        public void HigherStatusOpinionsPullLowerStatusNpcs()
        {
            var graph = new SocialGraph(TeamBuildingCast.PlayerId, TeamBuildingCast.CoreCast());
            graph.Set("morgan", "player", new RelationshipValues(10, 10, 0, 50)); // status 4
            graph.Set("sam", "player", new RelationshipValues(60, 60, 0, 0));     // status 1
            graph.Set("alex", "player", new RelationshipValues(60, 60, 0, 0));    // status 3
            graph.Set("priya", "player", new RelationshipValues(60, 60, 0, 0));   // status 3

            SocialRules.ApplyStatusSpread(graph, new[] { "morgan", "sam", "alex", "priya" }, Tuning);

            Assert.That(graph.TowardPlayer("sam").Trust, Is.EqualTo(51).Within(0.01f), "Morgan (status 4) pulls Sam by 3 x 3.");
            Assert.That(graph.TowardPlayer("alex").Trust, Is.EqualTo(57).Within(0.01f), "Morgan pulls Alex by 1 x 3.");
            Assert.That(graph.TowardPlayer("morgan").Trust, Is.EqualTo(10).Within(0.01f), "Nobody outranks Morgan.");
        }

        [Test]
        public void FearOnlyWorksWhileWatched()
        {
            var feared = new RelationshipValues(10, 10, 100, 0);
            float watched = SocialRules.WillingnessScore(feared, true, 0, Tuning);
            float unwatched = SocialRules.WillingnessScore(feared, false, 0, Tuning);

            Assert.That(SocialRules.Classify(watched, Tuning), Is.EqualTo(Willingness.Reluctant));
            Assert.That(SocialRules.Classify(unwatched, Tuning), Is.EqualTo(Willingness.Refuse));
            Assert.That(SocialRules.KeepsWorkingUnsupervised(feared, Tuning), Is.False);
            Assert.That(SocialRules.KeepsWorkingUnsupervised(new RelationshipValues(10, 60, 0, 0), Tuning), Is.True);
        }

        [Test]
        public void HighAngerLowersWillingness()
        {
            var calm = SocialRules.WillingnessScore(new RelationshipValues(80, 80, 0, 20), true, 0, Tuning);
            var furious = SocialRules.WillingnessScore(new RelationshipValues(80, 80, 0, 100), true, 0, Tuning);
            Assert.That(SocialRules.Classify(calm, Tuning), Is.EqualTo(Willingness.Help));
            Assert.That(furious, Is.EqualTo(calm - 25).Within(0.01f));
        }

        [Test]
        public void PlayerLinesAreLimitedToFifteenWords()
        {
            Assert.That(PlayerLine.CountWords("  Morgan,   you were closest during the trust fall. Just saying. "), Is.EqualTo(10));
            Assert.That(PlayerLine.CountWords("- -- !"), Is.EqualTo(0));
            Assert.That(PlayerLine.IsValid(string.Join(" ", Enumerable.Repeat("word", 15)), 15), Is.True);
            Assert.That(PlayerLine.IsValid(string.Join(" ", Enumerable.Repeat("word", 16)), 15), Is.False);
            Assert.That(PlayerLine.IsValid("   ", 15), Is.False);
        }

        [Test]
        public void LineBudgetRunsOut()
        {
            var budget = new LineBudget(2);
            Assert.That(budget.TrySpend(), Is.True);
            Assert.That(budget.TrySpend(), Is.True);
            Assert.That(budget.TrySpend(), Is.False);
            Assert.That(budget.IsExhausted, Is.True);
        }
    }
}
