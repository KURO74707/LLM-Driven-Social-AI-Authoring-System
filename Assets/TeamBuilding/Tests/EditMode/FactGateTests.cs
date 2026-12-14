using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class FactGateTests
    {
        private static SocialGraph NewGraph() => new SocialGraph(TeamBuildingCast.PlayerId, TeamBuildingCast.FullCast());

        private static FactReveal Find(SocialGraph graph, string npc, string fact, bool hotButton = false) =>
            FactGate.Evaluate(graph, npc, hotButton).FirstOrDefault(r => r.Fact.Id == fact);

        [Test]
        public void CoverStoriesAreAlwaysAvailable()
        {
            var graph = NewGraph();
            Assert.That(Find(graph, "alex", "a1_alibi")?.Kind, Is.EqualTo(RevealKind.Truthful));
            Assert.That(Find(graph, "alex", "a2_audit"), Is.Null);
        }

        [Test]
        public void RespectUnlocksTheTruth()
        {
            var graph = NewGraph();
            graph.Set("morgan", "player", new RelationshipValues(50, 65, 0, 10));
            Assert.That(Find(graph, "morgan", "m2_priya_pulled_aside")?.Kind, Is.EqualTo(RevealKind.Truthful));
        }

        [Test]
        public void AngerBlurtNeedsAHotButtonThisTurn()
        {
            var graph = NewGraph();
            graph.Set("morgan", "player", new RelationshipValues(10, 10, 0, 90));
            Assert.That(Find(graph, "morgan", "m2_priya_pulled_aside"), Is.Null);
            Assert.That(Find(graph, "morgan", "m2_priya_pulled_aside", hotButton: true)?.Kind, Is.EqualTo(RevealKind.Blurt));
        }

        [Test]
        public void FearAloneProducesAFearLie()
        {
            var graph = NewGraph();
            graph.Set("sam", "player", new RelationshipValues(10, 10, 80, 10));
            var reveal = Find(graph, "sam", "s3_shows_photo");
            Assert.That(reveal?.Kind, Is.EqualTo(RevealKind.FearLie));
            Assert.That(reveal.IsTrue, Is.False);
            Assert.That(reveal.Line, Does.Contain("whatever you say"));
        }

        [Test]
        public void FearLiesDoNotUnlockFollowUpFacts()
        {
            var graph = NewGraph();
            graph.Set("sam", "player", new RelationshipValues(10, 10, 80, 10));
            FactGate.Commit(graph, "sam", FactGate.Evaluate(graph, "sam", false));
            Assert.That(graph.RevealedFacts("sam"), Does.Not.Contain("s3_shows_photo"));
        }

        [Test]
        public void JordanCracksUnderFearAndTellsTheTruth()
        {
            var graph = NewGraph();
            graph.Set("jordan", "player", new RelationshipValues(10, 10, 70, 10));
            Assert.That(Find(graph, "jordan", "j2_on_phone")?.Kind, Is.EqualTo(RevealKind.Truthful));
        }

        [Test]
        public void AlexConfessionNeedsEvidenceAndThePriorAdmission()
        {
            var graph = NewGraph();
            graph.Set("alex", "player", new RelationshipValues(70, 70, 0, 10));
            Assert.That(Find(graph, "alex", "a2_audit"), Is.Null, "The audit needs Greg's phone shown first.");

            graph.MarkEvidenceShown("alex", Evidence.GregsPhone);
            var audit = Find(graph, "alex", "a2_audit");
            Assert.That(audit?.Kind, Is.EqualTo(RevealKind.Truthful));
            Assert.That(Find(graph, "alex", "a3_confession"), Is.Null, "The confession needs the multitool and the audit admission.");

            FactGate.Commit(graph, "alex", new[] { audit });
            graph.MarkEvidenceShown("alex", Evidence.Multitool);
            Assert.That(Find(graph, "alex", "a3_confession")?.Kind, Is.EqualTo(RevealKind.Truthful));
        }

        [Test]
        public void PromptOnlyContainsAllowedFacts()
        {
            var graph = NewGraph();
            var allowed = FactGate.Evaluate(graph, "alex", false);
            string prompt = NpcPromptBuilder.Build(graph, "alex", allowed, null, null, "Riley");
            Assert.That(prompt, Does.Contain("in my tent"));
            Assert.That(prompt, Does.Not.Contain("I cut the rope"));
            Assert.That(prompt, Does.Not.Contain("expenses. Private meeting"));
            Assert.That(prompt, Does.Contain("Riley"));
            Assert.That(prompt, Does.Contain("NEVER say it out loud"));
            Assert.That(prompt, Does.Contain(NpcPromptBuilder.DefaultScene));
        }

        [Test]
        public void ActionsMustFitTheMoment()
        {
            var tuning = new SocialTuning();
            var furious = new RelationshipValues(20, 20, 0, 90);
            var calm = new RelationshipValues(50, 50, 0, 10);

            Assert.That(ActionPolicy.Allowed(calm, SocialEventKind.Dialogue, false, false, tuning), Is.EqualTo(new[] { NpcAction.Idle }));
            Assert.That(ActionPolicy.Allowed(furious, SocialEventKind.Dialogue, false, false, tuning), Does.Not.Contain(NpcAction.Attack),
                "Anger alone doesn't justify a shove.");
            Assert.That(ActionPolicy.Allowed(furious, SocialEventKind.Dialogue, true, false, tuning), Does.Contain(NpcAction.Attack));
            Assert.That(ActionPolicy.Allowed(furious, SocialEventKind.Shove, false, false, tuning), Does.Contain(NpcAction.Attack));
            Assert.That(ActionPolicy.Allowed(new RelationshipValues(20, 20, 80, 90), SocialEventKind.Shove, false, false, tuning),
                Does.Not.Contain(NpcAction.Attack), "Too scared to fight back.");
            Assert.That(ActionPolicy.Allowed(calm, SocialEventKind.Dialogue, false, true, tuning), Does.Contain(NpcAction.Push));
        }
    }
}
