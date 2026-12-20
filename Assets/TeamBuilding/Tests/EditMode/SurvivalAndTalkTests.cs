using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class SurvivalTests
    {
        private const string Player = "player";
        private static SocialGraph NewGraph() => new SocialGraph(Player, TeamBuildingCast.CoreCast());

        [Test]
        public void GatheringStopsAtYieldAndRefillsNextDay()
        {
            var stash = new SupplyStash();
            var spring = new ForageSpot("spring", Supply.Water, 3, "spring");
            for (int i = 0; i < 3; i++) Assert.That(stash.Gather(spring, Player, 1), Is.True);
            Assert.That(stash.Gather(spring, Player, 1), Is.False, "empty for the day");
            Assert.That(stash.Count(Supply.Water), Is.EqualTo(3));
            stash.NewDay();
            Assert.That(stash.Remaining(spring), Is.EqualTo(3));
            Assert.That(stash.Count(Supply.Water), Is.EqualTo(3), "the stash carries over");
        }

        [Test]
        public void BroughtByCountsPerActorAndDay()
        {
            var stash = new SupplyStash();
            var grove = new ForageSpot("grove", Supply.Food, 5, "coconut grove");
            stash.Gather(grove, "sam", 1);
            stash.Gather(grove, "sam", 1);
            stash.Gather(grove, Player, 1);
            stash.NewDay();
            stash.Gather(grove, "sam", 2);
            Assert.That(stash.BroughtBy("sam", 1), Is.EqualTo(2));
            Assert.That(stash.BroughtBy("sam", 2), Is.EqualTo(1));
            Assert.That(stash.BroughtBy("alex", 1), Is.EqualTo(0));
        }

        [Test]
        public void TakingFromAPrivateSpotIsASearchOnTheOwner()
        {
            var stash = new ForageSpot("snack_stash", Supply.Food, 4, "snack stash", "alex", Evidence.Multitool);
            var spring = new ForageSpot("spring", Supply.Water, 3, "spring");
            var e = stash.ToSearchEvent(7, Player, new[] { "alex", "sam" });
            Assert.That(e.Kind, Is.EqualTo(SocialEventKind.Search));
            Assert.That(e.TargetId, Is.EqualTo("alex"));
            Assert.That(e.WitnessIds, Is.EquivalentTo(new[] { "alex", "sam" }));
            Assert.That(spring.ToSearchEvent(8, Player, new[] { "sam" }), Is.Null);
        }

        [Test]
        public void MissedQuotaCostsRespectPerMiss()
        {
            var graph = NewGraph();
            var tuning = new SocialTuning();
            var stash = new SupplyStash(food: 5, water: 1, materials: 0);
            var before = graph.TowardPlayer("sam");
            var missed = new DailyQuota(food: 4, water: 4, materials: 1).CheckAtSunset(stash, graph, tuning);
            Assert.That(missed, Is.EquivalentTo(new[] { Supply.Water, Supply.Materials }));
            var after = graph.TowardPlayer("sam");
            Assert.That(after.Respect - before.Respect, Is.EqualTo(-2 * tuning.QuotaMissRespect).Within(0.01f));
            Assert.That(after.Anger - before.Anger, Is.EqualTo(2 * tuning.QuotaMissAnger).Within(0.01f));
        }

        [Test]
        public void StarvingSomeoneWithFoodLeftIsOnPurposeAndEveryoneSeesIt()
        {
            var graph = NewGraph();
            var tuning = new SocialTuning();
            var stash = new SupplyStash(food: 10, water: 10);
            var present = new[] { "morgan", "sam", "alex", "priya" };
            var before = present.ToDictionary(id => id, graph.TowardPlayer);

            var results = Rationing.Serve(graph, stash, present, new[] { "sam", "alex", "priya" }, playerEats: true, tuning);

            var morgan = results.Single(r => r.NpcId == "morgan");
            Assert.That(morgan.Fed, Is.False);
            Assert.That(morgan.OnPurpose, Is.True);
            Assert.That(graph.TowardPlayer("morgan").Fear - before["morgan"].Fear, Is.EqualTo(tuning.RationDeliberateFear).Within(0.01f));
            Assert.That(graph.TowardPlayer("morgan").Anger - before["morgan"].Anger, Is.EqualTo(tuning.RationSkippedAnger).Within(0.01f));
            Assert.That(graph.TowardPlayer("sam").Trust - before["sam"].Trust, Is.EqualTo(tuning.RationFedTrust).Within(0.01f));
            Assert.That(graph.TowardPlayer("sam").Fear - before["sam"].Fear, Is.EqualTo(tuning.RationWitnessFear).Within(0.01f));
            Assert.That(stash.Count(Supply.Food), Is.EqualTo(6), "3 NPCs + the player ate");
        }

        [Test]
        public void RunningOutIsNotOnPurpose()
        {
            var graph = NewGraph();
            var stash = new SupplyStash(food: 2, water: 5);
            var results = Rationing.Serve(graph, stash, new[] { "morgan", "sam", "alex" }, new[] { "morgan", "sam", "alex" }, playerEats: false, new SocialTuning());
            Assert.That(results.Count(r => r.Fed), Is.EqualTo(2));
            var alex = results.Single(r => r.NpcId == "alex");
            Assert.That(alex.Fed, Is.False);
            Assert.That(alex.OnPurpose, Is.False);
            Assert.That(alex.Applied.Fear, Is.EqualTo(0).Within(0.01f));
        }

        [Test]
        public void LeaderWhoSkipsTheirMealWhenShortEarnsRespect()
        {
            var graph = NewGraph();
            var tuning = new SocialTuning();
            var stash = new SupplyStash(food: 2, water: 2);
            var before = graph.TowardPlayer("morgan");
            Rationing.Serve(graph, stash, new[] { "morgan", "sam", "alex" }, new[] { "morgan", "sam", "alex" }, playerEats: false, tuning);
            Assert.That(graph.TowardPlayer("morgan").Respect - before.Respect, Is.EqualTo(tuning.RationLeaderSacrificeRespect).Within(0.01f));
        }
    }

    public sealed class OverheardTests
    {
        private const string Player = "player";
        private static SocialGraph NewGraph() => new SocialGraph(Player, TeamBuildingCast.CoreCast());

        private static NpcConversation Spring(int day = 1) => new NpcConversation("t1_priya_morgan_spring", day, new[] { "priya", "morgan" }, "spring", null, 30,
            new[]
            {
                new ConversationLine("priya", "We agreed. It was an accident.", "Water's cold today."),
                new ConversationLine("morgan", "You pulled me aside, Priya. That's why I was late.", "Sure. Cold.", "m2_priya_pulled_aside")
            }, "Priya and Morgan at the spring");

        [Test]
        public void SpeakersClamUpWhenTheyNoticeAPlayerTheyDontTrust()
        {
            var graph = NewGraph();
            var tuning = new SocialTuning();
            graph.Set("morgan", Player, new RelationshipValues(30, 50, 0, 20));
            Assert.That(Candor.SpeaksFreely(graph, "morgan", seesPlayer: true, distanceToPlayer: 6, tuning), Is.False);
            Assert.That(Candor.SpeaksFreely(graph, "morgan", seesPlayer: false, distanceToPlayer: 6, tuning), Is.True, "sneaking up from behind");
            Assert.That(Candor.SpeaksFreely(graph, "morgan", seesPlayer: true, distanceToPlayer: 15, tuning), Is.True, "too far to notice");
            graph.Set("morgan", Player, new RelationshipValues(70, 50, 0, 20));
            Assert.That(Candor.SpeaksFreely(graph, "morgan", seesPlayer: true, distanceToPlayer: 6, tuning), Is.True, "trusts the player");
        }

        [Test]
        public void AFactLineHeardClearlyRevealsTheFact()
        {
            var graph = NewGraph();
            var log = new OverheardLog();
            var talk = Spring();
            Assert.That(log.Record(talk, 1, Audibility.Muffled, false, graph), Is.Null);
            Assert.That(log.Record(talk, 1, Audibility.Clear, true, graph), Is.Null, "covered");
            Assert.That(graph.RevealedFacts("morgan"), Does.Not.Contain("m2_priya_pulled_aside"));

            var fresh = NewGraph();
            var reveal = new OverheardLog().Record(talk, 1, Audibility.Clear, false, fresh);
            Assert.That(reveal, Is.Not.Null);
            Assert.That(reveal.Fact.Id, Is.EqualTo("m2_priya_pulled_aside"));
            Assert.That(fresh.RevealedFacts("morgan"), Does.Contain("m2_priya_pulled_aside"));
        }

        [Test]
        public void OutcomesFollowWhatWasHeard()
        {
            var graph = NewGraph();
            var heard = new OverheardLog();
            heard.Record(Spring(), 0, Audibility.Clear, false, graph);
            Assert.That(heard.Outcome("t1_priya_morgan_spring"), Is.EqualTo(OverheardOutcome.Heard));

            var covered = new OverheardLog();
            covered.Record(Spring(), 0, Audibility.Clear, false, graph);
            covered.Record(Spring(), 1, Audibility.Clear, true, graph);
            Assert.That(covered.Outcome("t1_priya_morgan_spring"), Is.EqualTo(OverheardOutcome.Covered));

            var partial = new OverheardLog();
            partial.Record(Spring(), 0, Audibility.Muffled, false, graph);
            Assert.That(partial.Outcome("t1_priya_morgan_spring"), Is.EqualTo(OverheardOutcome.Partial));

            var missed = new OverheardLog();
            missed.Schedule(Spring());
            Assert.That(missed.Outcome("t1_priya_morgan_spring"), Is.EqualTo(OverheardOutcome.Missed));
        }

        [Test]
        public void MissedListsOnlyThatDay()
        {
            var log = new OverheardLog();
            log.Schedule(Spring(1));
            log.Schedule(new NpcConversation("t2_x", 2, new[] { "sam", "alex" }, "grove", null, 0,
                new[] { new ConversationLine("sam", "Hi.") }, "Sam and Alex"));
            Assert.That(log.Missed(1).Select(c => c.Id), Is.EquivalentTo(new[] { "t1_priya_morgan_spring" }));
            Assert.That(log.Missed(2).Select(c => c.Id), Is.EquivalentTo(new[] { "t2_x" }));
        }
    }

    public sealed class PrivateTalkTests
    {
        private const string Player = "player";
        private static SocialGraph NewGraph() => new SocialGraph(Player, TeamBuildingCast.CoreCast());

        [Test]
        public void PullAsideAnswerFollowsTrustRespectAndFear()
        {
            var t = new SocialTuning();
            Assert.That(PullAside.Answer(new RelationshipValues(60, 20, 0, 0), t), Is.EqualTo(PullAsideAnswer.Willing));
            Assert.That(PullAside.Answer(new RelationshipValues(20, 60, 0, 0), t), Is.EqualTo(PullAsideAnswer.Willing));
            Assert.That(PullAside.Answer(new RelationshipValues(20, 20, 70, 0), t), Is.EqualTo(PullAsideAnswer.Compelled));
            Assert.That(PullAside.Answer(new RelationshipValues(20, 20, 10, 0), t), Is.EqualTo(PullAsideAnswer.Refuses));
        }

        [Test]
        public void SuspicionStartsAtTheThresholdAndIsPerPartner()
        {
            var graph = NewGraph();
            var t = new SocialTuning();
            var log = new PrivateTalkLog();
            var before = graph.TowardPlayer("morgan");
            var beforeSam = graph.Get("morgan", "sam");

            var first = log.Begin("sam", 1, PrivateChannel.InPerson);
            Assert.That(log.RecordSeen(first, new[] { "morgan" }, graph, t), Is.Empty);
            Assert.That(graph.TowardPlayer("morgan").Trust, Is.EqualTo(before.Trust));

            var other = log.Begin("alex", 1, PrivateChannel.InPerson);
            Assert.That(log.RecordSeen(other, new[] { "morgan" }, graph, t), Is.Empty, "a different partner has its own count");

            var second = log.Begin("sam", 1, PrivateChannel.InPerson);
            var reports = log.RecordSeen(second, new[] { "morgan" }, graph, t);
            Assert.That(reports.Single().Sightings, Is.EqualTo(2));
            Assert.That(graph.TowardPlayer("morgan").Trust - before.Trust, Is.EqualTo(-t.PrivateSuspicionTrust).Within(0.01f));
            Assert.That(graph.TowardPlayer("morgan").Anger - before.Anger, Is.EqualTo(t.PrivateSuspicionAnger).Within(0.01f));
            Assert.That(graph.Get("morgan", "sam").Trust - beforeSam.Trust, Is.EqualTo(-t.PrivateSuspicionPartnerTrust).Within(0.01f));
        }

        [Test]
        public void TheSameObserverCountsOncePerTalk()
        {
            var graph = NewGraph();
            var log = new PrivateTalkLog();
            var talk = log.Begin("sam", 1, PrivateChannel.InPerson);
            log.RecordSeen(talk, new[] { "morgan" }, graph, null);
            log.RecordSeen(talk, new[] { "morgan", "morgan" }, graph, null);
            Assert.That(log.Sightings("morgan", "sam"), Is.EqualTo(1));
        }

        [Test]
        public void OnlyALowTrustOrAngryPartnerLeaks()
        {
            var graph = NewGraph();
            var log = new PrivateTalkLog();
            graph.Set("sam", Player, new RelationshipValues(70, 50, 0, 10));
            var trusted = log.Begin("sam", 1, PrivateChannel.InPerson);
            trusted.AddPlayerLine("I think Alex is lying.");
            log.End(trusted, graph, null);
            Assert.That(trusted.WillLeak, Is.False);

            graph.Set("sam", Player, new RelationshipValues(20, 50, 0, 10));
            var distrust = log.Begin("sam", 1, PrivateChannel.InPerson);
            distrust.AddPlayerLine("I think Alex is lying.");
            log.End(distrust, graph, null);
            Assert.That(distrust.WillLeak, Is.True);

            graph.Set("sam", Player, new RelationshipValues(70, 50, 0, 80));
            var angry = log.Begin("sam", 1, PrivateChannel.InPerson);
            angry.AddPlayerLine("Calm down.");
            log.End(angry, graph, null);
            Assert.That(angry.WillLeak, Is.True);
        }

        [Test]
        public void LeakGoesToTheNamedNpcWithDoubleEffectOtherwiseToWhoeverThePartnerTrustsMost()
        {
            var graph = NewGraph();
            var t = new SocialTuning();
            var log = new PrivateTalkLog();
            graph.Set("sam", Player, new RelationshipValues(10, 50, 0, 10));
            graph.Set("sam", "priya", new RelationshipValues(90, 50, 0, 0));
            var present = new[] { "sam", "morgan", "priya" };

            var namedTalk = log.Begin("sam", 1, PrivateChannel.InPerson);
            namedTalk.AddPlayerLine("Don't trust Morgan.");
            log.End(namedTalk, graph, t);
            var morganBefore = graph.TowardPlayer("morgan").Trust;
            var named = log.SpreadLeaks(graph, present, null, t).Single();
            Assert.That(named.ListenerIds.Single(), Is.EqualTo("morgan"));
            Assert.That(named.ListenerNamed, Is.True);
            Assert.That(named.Quote, Is.EqualTo("Don't trust Morgan."));
            Assert.That(graph.TowardPlayer("morgan").Trust - morganBefore, Is.EqualTo(-2 * t.LeakTrust).Within(0.01f));

            var plainTalk = log.Begin("sam", 2, PrivateChannel.InPerson);
            plainTalk.AddPlayerLine("Keep your eyes open.");
            log.End(plainTalk, graph, t);
            var plain = log.SpreadLeaks(graph, present, null, t).Single();
            Assert.That(plain.ListenerIds.Single(), Is.EqualTo("priya"), "Sam trusts Priya most");
            Assert.That(plain.ListenerNamed, Is.False);
        }

        [Test]
        public void EvidenceShownPrivatelySpreadsWithTheLeakIncludingThePlayersSecret()
        {
            var graph = NewGraph();
            var log = new PrivateTalkLog();
            graph.Set("sam", Player, new RelationshipValues(10, 50, 0, 10));
            var talk = log.Begin("sam", 1, PrivateChannel.InPerson);
            talk.AddShownClue(Evidence.GregsPhone);
            log.End(talk, graph, null);
            var leak = log.SpreadLeaks(graph, new[] { "sam", "alex" }, Evidence.All(), null).Single();
            Assert.That(leak.SpreadClueIds, Does.Contain(Evidence.GregsPhone));
            Assert.That(graph.ShownEvidence("alex"), Does.Contain(Evidence.GregsPhone));
            Assert.That(graph.KnowsPlayerSecret("alex"), Is.True);
        }

        [Test]
        public void ATalkLeaksOnlyOnce()
        {
            var graph = NewGraph();
            var log = new PrivateTalkLog();
            graph.Set("sam", Player, new RelationshipValues(10, 50, 0, 10));
            var talk = log.Begin("sam", 1, PrivateChannel.InPerson);
            talk.AddPlayerLine("Between us.");
            log.End(talk, graph, null);
            Assert.That(log.SpreadLeaks(graph, new[] { "sam", "alex" }, null, null).Count, Is.EqualTo(1));
            Assert.That(log.SpreadLeaks(graph, new[] { "sam", "alex" }, null, null), Is.Empty);
        }

        [Test]
        public void AFuriousDmPartnerScreenshotsToTheGroupChat()
        {
            var graph = NewGraph();
            var t = new SocialTuning();
            var log = new PrivateTalkLog();
            var inPerson = log.Begin("morgan", 1, PrivateChannel.InPerson);
            inPerson.AddPlayerLine("Back off.");
            var dm = log.Begin("morgan", 1, PrivateChannel.Dm);
            dm.AddPlayerLine("Back off or you're staying on the island.");

            graph.Set("morgan", Player, new RelationshipValues(30, 50, 0, 60));
            Assert.That(log.Screenshot(dm, graph, null, t), Is.Null, "not angry enough");
            graph.Set("morgan", Player, new RelationshipValues(30, 50, 0, 90));
            Assert.That(log.Screenshot(inPerson, graph, null, t), Is.Null, "only DMs");

            var samBefore = graph.TowardPlayer("sam").Trust;
            var shot = log.Screenshot(dm, graph, null, t);
            Assert.That(shot.ToGroupChat, Is.True);
            Assert.That(shot.ListenerIds, Is.EquivalentTo(new[] { "sam", "alex", "priya" }));
            Assert.That(graph.TowardPlayer("sam").Trust - samBefore, Is.EqualTo(-t.LeakTrust).Within(0.01f));
            Assert.That(log.Screenshot(dm, graph, null, t), Is.Null, "once only");
        }
    }
}
