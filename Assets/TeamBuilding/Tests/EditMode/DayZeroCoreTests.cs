using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class DayZeroCoreTests
    {
        private static readonly SocialTuning Tuning = new SocialTuning();
        private static SocialGraph DayZero() => new SocialGraph(TeamBuildingCast.PlayerId, DayZeroContent.Cast());

        [Test]
        public void DirectMessagesArePrivateAndGroupMessagesArePublic()
        {
            var inbox = new ChatInbox("player", new[] { "greg", "morgan", "sam", "alex", "priya" });
            var dm = inbox.ToEvent(1, ChatInbox.DmId("sam"), "player", "Sure, pitch your tent next to mine.");
            Assert.That(dm.Kind, Is.EqualTo(SocialEventKind.Text));
            Assert.That(dm.WitnessIds, Is.EqualTo(new[] { "sam" }));
            Assert.That(dm.TargetId, Is.EqualTo("sam"));

            var group = inbox.ToEvent(2, ChatInbox.GroupId, "morgan", "Some of us carried the crate.");
            Assert.That(group.WitnessIds, Is.EquivalentTo(new[] { "player", "greg", "sam", "alex", "priya" }));
            Assert.That(group.TargetId, Is.Null);
            Assert.That(group.IsPublicFor("sam"), Is.True, "Pride applies to group messages.");
            Assert.That(dm.IsPublicFor("sam"), Is.False);
        }

        [Test]
        public void TextsIgnoreProximity()
        {
            var nearby = new[] { new Observer("morgan", 1, true) };
            Assert.That(Perception.Witnesses(nearby, SocialEventKind.Text, "player", Tuning), Is.Empty,
                "Standing next to someone doesn't let you read their DMs.");
        }

        [Test]
        public void InboxCountsUnreadFromOthersOnly()
        {
            var inbox = new ChatInbox("player", new[] { "sam" });
            inbox.Post(ChatInbox.DmId("sam"), "sam", "hey sorry to bother u", scripted: true);
            inbox.Post(ChatInbox.DmId("sam"), "player", "No bother!", scripted: false);
            Assert.That(inbox.Get(ChatInbox.DmId("sam")).Unread, Is.EqualTo(1));
            inbox.Get(ChatInbox.DmId("sam")).MarkRead();
            Assert.That(inbox.TotalUnread, Is.EqualTo(0));
            Assert.Throws<System.ArgumentException>(() => inbox.Post(ChatInbox.DmId("sam"), "alex", "hi", true));
        }

        [Test]
        public void HotButtonQuotesWorkForTexts()
        {
            var text = new SocialEvent(3, SocialEventKind.Text, "player", "alex", "Alex, how much did all those snacks cost the company?", new[] { "alex" });
            Assert.That(DirectorProtocol.IsVerifiedHotButton(text, "how much did all those snacks cost", new SocialDelta(0, 0, 0, 5), Tuning), Is.True);
        }

        [Test]
        public void TutorialAdvancesInOrderAndCountsRepeats()
        {
            var tracker = new TutorialTracker(DayZeroContent.Steps());
            Assert.That(tracker.Current.Id, Is.EqualTo("walk"));
            Assert.That(tracker.Report(PlayerAction.Talked), Is.False, "Talking early doesn't skip ahead.");
            tracker.Report(PlayerAction.Moved);
            tracker.Report(PlayerAction.LookedAround);
            tracker.Report(PlayerAction.OpenedApp);
            Assert.That(tracker.Current.Id, Is.EqualTo("talk"));
            Assert.That(tracker.Report(PlayerAction.Talked), Is.False, "Needs two coworkers.");
            Assert.That(tracker.Report(PlayerAction.Talked), Is.True);
            Assert.That(tracker.Current.Id, Is.EqualTo("push"));
            tracker.Skip();
            Assert.That(tracker.Current.Id, Is.EqualTo("notice_slacker"));
        }

        [Test]
        public void BeatsFireOnceAfterTheirStepAndDelay()
        {
            var scheduler = new BeatScheduler(DayZeroContent.Beats());
            Assert.That(scheduler.Due(1).Select(b => b.Id), Is.Empty);
            Assert.That(scheduler.Due(9).Select(b => b.Id), Is.EqualTo(new[] { "welcome", "app_install" }));
            Assert.That(scheduler.Due(10), Is.Empty, "Each beat fires once.");

            scheduler.StepCompleted("open_app", 20);
            Assert.That(scheduler.Due(21).Select(b => b.Id), Is.EqualTo(new[] { "lead_pick" }));
            Assert.That(scheduler.Due(25).Select(b => b.Id), Is.EqualTo(new[] { "morgan_reacts" }));
            Assert.That(scheduler.HasFired("greg_night"), Is.False);
        }

        [Test]
        public void EveryBeatWaitsForARealStep()
        {
            var stepIds = new HashSet<string>(DayZeroContent.Steps().Select(s => s.Id));
            foreach (var beat in DayZeroContent.Beats())
                Assert.That(beat.AfterStep == null || stepIds.Contains(beat.AfterStep), Is.True, $"Beat '{beat.Id}' waits for unknown step '{beat.AfterStep}'.");
        }

        [Test]
        public void IcebreakerLiesAreCheckedAndVaried()
        {
            var turns = DayZeroContent.Icebreaker();
            Assert.That(turns.Select(t => t.LieIndex).Distinct().Count(), Is.GreaterThan(1), "Lies shouldn't always be in the same slot.");
            var alex = turns.Single(t => t.NpcId == "alex");
            Assert.That(alex.IsLie(0), Is.True);
            Assert.That(alex.GuessLine(0, "Alex"), Does.Contain("expensed"));
            Assert.That(PlayerLine.CountWords(alex.GuessLine(0, "Alex")), Is.LessThanOrEqualTo(Tuning.MaxWordsPerLine));
        }

        [Test]
        public void GregCannotLeakWhatHeDoesNotKnow()
        {
            var graph = DayZero();
            graph.Set("greg", "player", new RelationshipValues(100, 100, 100, 100));
            string prompt = NpcPromptBuilder.Build(graph, "greg", FactGate.Evaluate(graph, "greg", true), null, null, "Jo",
                situation: NpcPromptBuilder.ArrivalSituation);
            foreach (var secret in new[] { "layoff", "audit", "expense", "restructuring", "list" })
                Assert.That(prompt.ToLowerInvariant(), Does.Not.Contain(secret), $"Greg's prompt mentions '{secret}'.");
            Assert.That(prompt, Does.Contain("trust fall"));
            Assert.That(prompt, Does.Not.Contain("died"));
        }

        [Test]
        public void DayZeroNpcsDontKnowAboutTheDeath()
        {
            var graph = DayZero();
            var alexFacts = FactGate.Evaluate(graph, "alex", false).Select(f => f.Fact.Id).ToList();
            Assert.That(alexFacts, Is.EqualTo(new[] { "a0_meetings_with_sand" }));
            Assert.That(graph.GetNpc("alex").HotButtons.Select(h => h.Id), Does.Contain("expenses"), "Personality carries over.");
        }

        [Test]
        public void CarryOverIsCappedAndDropsGreg()
        {
            var day0 = DayZero();
            var start = DayCarryOver.Snapshot(day0);
            day0.Set("morgan", "player", new RelationshipValues(50, 10, 0, 60));  // respect -40, anger +50
            day0.Set("sam", "player", new RelationshipValues(57, 50, 0, 10));     // trust +7
            day0.Set("greg", "player", new RelationshipValues(100, 100, 0, 0));

            var day1 = new SocialGraph(TeamBuildingCast.PlayerId, TeamBuildingCast.CoreCast());
            var before = DayCarryOver.Snapshot(day1);
            var applied = DayCarryOver.Apply(start, day0, day1, Tuning);

            Assert.That(applied.ContainsKey("greg"), Is.False);
            Assert.That(day1.TowardPlayer("morgan").Respect, Is.EqualTo(before["morgan"].Respect - 15).Within(1e-4));
            Assert.That(day1.TowardPlayer("morgan").Anger, Is.EqualTo(before["morgan"].Anger + 15).Within(1e-4));
            Assert.That(day1.TowardPlayer("sam").Trust, Is.EqualTo(before["sam"].Trust + 7).Within(1e-4));
            Assert.That(day1.RevealedFacts("morgan"), Is.Empty, "Clues are never carried.");

            var notes = DayCarryOver.Notes(applied, day1, DayCarryOver.DefaultTemplates, Tuning);
            Assert.That(notes.Count, Is.EqualTo(3));
            Assert.That(notes[0].NpcId, Is.EqualTo("morgan"));
            Assert.That(notes.Select(n => n.Text), Does.Contain("Morgan noticed you leading from the back."));
            Assert.That(notes.Select(n => n.Text), Does.Contain("Sam thinks you meant what you said."));
        }
    }
}
