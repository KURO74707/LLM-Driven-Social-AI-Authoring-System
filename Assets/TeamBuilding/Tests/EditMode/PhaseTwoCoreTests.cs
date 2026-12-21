using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class PhaseTwoCoreTests
    {
        private static readonly SocialTuning Tuning = new SocialTuning();

        [Test]
        public void WordsNeedEarshotAndActsNeedSight()
        {
            var observers = new[]
            {
                new Observer("morgan", 5, false),   // close, behind a rock
                new Observer("sam", 15, true),      // far, in view
                new Observer("alex", 30, true)      // too far for anything
            };
            Assert.That(Perception.Witnesses(observers, SocialEventKind.Dialogue, "player", Tuning), Is.EqualTo(new[] { "morgan" }));
            Assert.That(Perception.Witnesses(observers, SocialEventKind.Shove, "player", Tuning), Is.EqualTo(new[] { "sam" }));
            Assert.That(Perception.Witnesses(new[] { new Observer("morgan", 1, true) }, SocialEventKind.Dialogue, "morgan", Tuning), Is.Empty,
                "The actor never witnesses their own event.");
        }

        [Test]
        public void PlayerOnlyWatchesWhatIsOnScreen()
        {
            Assert.That(Perception.PlayerWatches(0.5f, 0.5f, 10, 10, true, Tuning), Is.True);
            Assert.That(Perception.PlayerWatches(0.5f, 0.5f, -3, 3, true, Tuning), Is.False, "Behind the camera.");
            Assert.That(Perception.PlayerWatches(0.02f, 0.5f, 10, 10, true, Tuning), Is.False, "At the screen edge.");
            Assert.That(Perception.PlayerWatches(0.5f, 0.5f, 10, 10, false, Tuning), Is.False, "Behind a rock.");
            Assert.That(Perception.PlayerWatches(0.5f, 0.5f, 30, 30, true, Tuning), Is.False, "Too far.");
        }

        [Test]
        public void JobNeedsEnoughBodiesBeforeItMoves()
        {
            var job = new JobState("crate", requiredBodies: 2, secondsAtRequiredEffort: 10);
            job.Tick(5, new Dictionary<string, float> { ["player"] = 1 }, "player");
            Assert.That(job.Progress, Is.EqualTo(0));

            job.Tick(5, new Dictionary<string, float> { ["player"] = 1, ["sam"] = 1 }, "player");
            Assert.That(job.Progress, Is.EqualTo(0.5f).Within(1e-4));

            job.Tick(5, new Dictionary<string, float> { ["player"] = 1, ["sam"] = 0.5f }, "player");
            Assert.That(job.Progress, Is.EqualTo(0.5f).Within(1e-4), "A reluctant helper alone doesn't make up a second body.");

            job.Tick(5, new Dictionary<string, float> { ["morgan"] = 1, ["sam"] = 1, ["alex"] = 1 }, "player");
            Assert.That(job.IsComplete, Is.True, "Three workers go 1.5x faster.");
            Assert.That(job.EverContributed, Is.EquivalentTo(new[] { "player", "sam", "morgan", "alex" }));
        }

        [Test]
        public void LeadershipReportReflectsThePlayersShare()
        {
            var job = new JobState("crate", 2, 600);
            job.Tick(30, new Dictionary<string, float> { ["player"] = 1, ["sam"] = 1 }, "player");
            Assert.That(job.TakeLeadershipReport(Tuning), Is.Null, "Interval not finished.");
            job.Tick(15, new Dictionary<string, float> { ["sam"] = 1, ["alex"] = 1 }, "player");
            Assert.That(job.TakeLeadershipReport(Tuning), Is.EqualTo(SocialEventKind.WorkAlongside));

            job.Tick(45, new Dictionary<string, float> { ["sam"] = 1, ["alex"] = 1 }, "player");
            Assert.That(job.TakeLeadershipReport(Tuning), Is.EqualTo(SocialEventKind.LeadFromBack));
            Assert.That(job.PlayerShare, Is.EqualTo(30f / 90f).Within(1e-4));
        }

        [Test]
        public void EvidenceIsCollectedOnce()
        {
            var inventory = new EvidenceInventory();
            var rope = Evidence.All().First(c => c.Id == Evidence.CutRope);
            int added = 0;
            inventory.Added += _ => added++;
            Assert.That(inventory.Add(rope), Is.True);
            Assert.That(inventory.Add(rope), Is.False);
            Assert.That(inventory.Has(Evidence.CutRope), Is.True);
            Assert.That(added, Is.EqualTo(1));
        }

        [Test]
        public void ShowingGregsPhoneRevealsThePlayersSecretToEveryoneWhoSawIt()
        {
            var graph = new SocialGraph(TeamBuildingCast.PlayerId, TeamBuildingCast.CoreCast());
            var phone = Evidence.All().Single(c => c.Id == Evidence.GregsPhone);
            var show = new SocialEvent(4, SocialEventKind.ShowEvidence, "player", "alex", "Explain this.", new[] { "alex", "morgan" }, clue: phone);
            Assert.That(show.Describe(), Does.Contain("Expense audit"));

            string json = @"{""updates"":[
              {""npc_id"":""alex"",""toward_actor"":{""trust"":0,""respect"":0,""fear"":2,""anger"":0},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Uh oh."",""hot_button"":""none"",""hot_button_quote"":""""},
              {""npc_id"":""morgan"",""toward_actor"":{""trust"":-3,""respect"":0,""fear"":0,""anger"":0},""toward_target"":{""trust"":-2,""respect"":0,""fear"":0,""anger"":0},""thought"":""Well, well. The boss had a motive too."",""hot_button"":""none"",""hot_button_quote"":""""}],
              ""responders"":[]}";
            Assert.That(DirectorProtocol.TryParse(json, graph, show, Tuning, out var result, out var error), Is.True, error);
            DirectorProtocol.Apply(graph, show, result, Tuning);

            Assert.That(graph.KnowsPlayerSecret("alex") && graph.KnowsPlayerSecret("morgan"), Is.True);
            Assert.That(graph.KnowsPlayerSecret("sam"), Is.False);
            Assert.That(graph.ShownEvidence("alex"), Does.Contain(Evidence.GregsPhone));
            Assert.That(graph.ShownEvidence("morgan"), Does.Not.Contain(Evidence.GregsPhone), "Fact gates count evidence only for the person it was shown to.");
            string prompt = NpcPromptBuilder.Build(graph, "morgan", FactGate.Evaluate(graph, "morgan", false), null, null, "Riley");
            Assert.That(prompt, Does.Contain("layoff list too"));
        }

        [Test]
        public void BehaviorFollowsAllowedActionsAndFeelings()
        {
            Assert.That(NpcBehaviorRules.FromActionType(null, NpcBehavior.Push, true), Is.EqualTo(NpcBehavior.Push));
            Assert.That(NpcBehaviorRules.FromActionType(NpcAction.Push, NpcBehavior.Idle, false), Is.EqualTo(NpcBehavior.Idle));
            Assert.That(NpcBehaviorRules.FromActionType(NpcAction.Attack, NpcBehavior.Idle, false), Is.EqualTo(NpcBehavior.Shove));

            var scared = new RelationshipValues(30, 20, 70, 20);
            Assert.That(NpcBehaviorRules.ShouldKeepAway(scared, NpcBehavior.Idle, Tuning), Is.True);
            Assert.That(NpcBehaviorRules.ShouldKeepAway(scared, NpcBehavior.Push, Tuning), Is.False, "Busy NPCs keep working.");

            Assert.That(NpcBehaviorRules.KeepsPushing(scared, Willingness.Reluctant, true, Tuning), Is.True);
            Assert.That(NpcBehaviorRules.KeepsPushing(scared, Willingness.Reluctant, false, Tuning), Is.False, "Fear only works while watched.");
            Assert.That(NpcBehaviorRules.KeepsPushing(new RelationshipValues(30, 70, 0, 0), Willingness.Help, false, Tuning), Is.True);
            Assert.That(NpcBehaviorRules.Effort(Willingness.Reluctant, Tuning), Is.EqualTo(0.5f));
        }
    }
}
