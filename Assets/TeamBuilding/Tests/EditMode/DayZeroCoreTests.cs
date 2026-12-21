using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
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
            Assert.That(dm.ThreadId, Is.EqualTo("dm_sam"));
            var mention = inbox.ToEvent(2, ChatInbox.GroupId, "player", "Any ideas?", "sam");
            Assert.That(mention.TargetId, Is.EqualTo(dm.TargetId));
            Assert.That(mention.ThreadId, Is.EqualTo(ChatInbox.GroupId));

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
        public void CompactScoringKeepsAllFiveWitnessesAndTwoGroupResponders()
        {
            var graph = DayZero();
            var inbox = new ChatInbox("player", graph.Npcs.Select(n => n.Id));
            var group = inbox.ToEvent(1, ChatInbox.GroupId, "player", "Any thoughts?");
            var schema = DirectorProtocol.ResponseFormat(graph, group, Tuning, true)["json_schema"]["schema"]["properties"];
            Assert.That((int)schema["updates"]["minItems"], Is.EqualTo(5));
            var fields = schema["updates"]["items"]["properties"];
            Assert.That(fields["toward_target"], Is.Null);
            Assert.That((int)fields["toward_actor"]["maxItems"], Is.EqualTo(4));
            var updates = new JArray(group.WitnessIds.Select(id => new JObject
            {
                ["npc_id"] = id, ["toward_actor"] = new JArray(2, -1, 0, 4),
                ["thought"] = "Fine.", ["hot_button"] = "none", ["hot_button_quote"] = ""
            }));
            var raw = new JObject { ["updates"] = updates, ["responders"] = new JArray("sam", "alex") };
            Assert.That(DirectorProtocol.TryParse(raw.ToString(), graph, group, Tuning, out var result, out _, true), Is.True);
            Assert.That(result.Responders, Is.EqualTo(new[] { "sam", "alex" }));
            Assert.That(result.Updates.All(u => u.TowardTarget.IsZero && u.TowardActor.Anger == 4), Is.True);

            var mention = inbox.ToEvent(2, ChatInbox.GroupId, "player", "Any thoughts?", "morgan");
            Assert.That(DirectorProtocol.TryParse(raw.ToString(), graph, mention, Tuning, out _, out _, true), Is.False);
            foreach (var update in updates) update["toward_target"] = new JArray(1, 2, 3, 4);
            Assert.That(DirectorProtocol.TryParse(raw.ToString(), graph, mention, Tuning, out result, out _, true), Is.True);
            Assert.That(result.Responders, Is.EqualTo(new[] { "morgan", "sam" }));
            Assert.That(result.Updates.First().TowardTarget.Respect, Is.EqualTo(2));
            updates[0]["toward_actor"] = new JArray(1, 2, 3);
            Assert.That(DirectorProtocol.TryParse(raw.ToString(), graph, group, Tuning, out _, out _, true), Is.False);
        }

        [Test]
        public void ScoringUsesTheRightDay()
        {
            Assert.That(DirectorProtocol.BuildSystemPrompt(Tuning, true), Does.Contain("alive").And.Not.Contain("died"));
            Assert.That(DirectorProtocol.BuildSystemPrompt(Tuning), Does.Contain("died"));
        }

        [TestCase("How is work?")]
        [TestCase("Any layoffs?")]
        [TestCase("The AUDIT?")]
        public void GregDeflectsLeadingQuestions(string question)
        {
            Assert.That(DayZeroContent.GuardReply("greg", question, "Yes."), Is.EqualTo(DayZeroContent.Deflection));
            Assert.That(DayZeroContent.GuardReply("greg", "Hi", "An audit tomorrow."), Is.EqualTo(DayZeroContent.Deflection));
            Assert.That(DayZeroContent.GuardReply("greg", "Hi", "Welcome!"), Is.EqualTo("Welcome!"));
            Assert.That(DayZeroContent.GuardReply("sam", question, "Hmm"), Is.EqualTo("Hmm"));
        }

        [Test]
        public void TalkLessonTeachesEnterAndKeepsTheAuditOutOfStageDirections()
        {
            var talk = DayZeroContent.Steps().Single(s => s.Waits == PlayerAction.Talked);
            Assert.That(talk.Hint, Does.Contain("Enter").And.Not.Contain("Tab"));
            var cue = DayZeroContent.Beats().Single(b => b.StageCue == "alex_greg_argue");
            Assert.That(cue.Text, Does.Not.Contain("audit"));
            Assert.That(DayZeroContent.ArgumentLine, Does.Contain("audit"));
            Assert.That(new IslandTuning().ConversationTurnSeconds, Is.EqualTo(.3f));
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
            Assert.That(tracker.Remaining(PlayerAction.Talked), Is.EqualTo(2));
            Assert.That(tracker.Report(PlayerAction.Talked), Is.False, "Needs two coworkers.");
            Assert.That(tracker.Remaining(PlayerAction.Talked), Is.EqualTo(1));
            Assert.That(tracker.Report(PlayerAction.Talked), Is.True);
            Assert.That(tracker.Current.Id, Is.EqualTo("push"));
            tracker.Skip();
            Assert.That(tracker.Remaining(PlayerAction.Pushed), Is.Zero);
            Assert.That(tracker.Remaining(PlayerAction.Talked), Is.Zero);
            Assert.That(tracker.Remaining(PlayerAction.PostedInGroup), Is.EqualTo(1));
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
        public void OnlyTheTellerReceivesReactionsForTheAuthoredAnswer()
        {
            var turn = DayZeroContent.Icebreaker().Single(t => t.NpcId == "sam");
            SocialEvent Guess(int i) => new SocialEvent(1, SocialEventKind.Dialogue, "player", turn.NpcId,
                turn.GuessLine(i, "Sam"), new[] { "sam", "alex" }, guessCorrect: turn.IsLie(i));
            Assert.That(DayZeroContent.GuessReactions(Guess(0), "sam"), Does.Contain("That one's true, actually."));
            Assert.That(DayZeroContent.GuessReactions(Guess(2), "sam"), Does.Contain("You got me."));
            Assert.That(DayZeroContent.GuessReactions(Guess(0), "alex"), Is.Null);
            var chat = new SocialEvent(2, SocialEventKind.Dialogue, "player", "sam", "Hi!", new[] { "sam" });
            Assert.That(DayZeroContent.GuessReactions(chat, "sam"), Is.Null);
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
