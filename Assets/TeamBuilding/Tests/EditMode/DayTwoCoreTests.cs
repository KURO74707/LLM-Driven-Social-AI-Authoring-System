using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class DayTwoCoreTests
    {
        private const string Player = "player";
        private static SocialGraph NewGraph() => new SocialGraph(Player, TeamBuildingCast.CoreCast());

        private static AppliedChange Change(string observer, RelationshipValues before, SocialDelta d, string subject = Player) =>
            new AppliedChange { ObserverId = observer, SubjectId = subject, Before = before, After = before.Plus(d) };

        private static SocialTuning Tuning(float statusSpread = 0) => new SocialTuning { StatusSpreadPerPoint = statusSpread };

        // ---------- Gossip ----------

        [Test]
        public void GossipReachesNonWitnessesScaledByTrustInTheTeller()
        {
            var graph = NewGraph();
            graph.Set("sam", "morgan", new RelationshipValues(80, 50, 0, 0));
            var shove = new SocialEvent(1, SocialEventKind.Shove, Player, "alex", "", new[] { "alex", "morgan" });
            var log = new GossipLog();
            log.Record(shove, new[]
            {
                Change("morgan", graph.TowardPlayer("morgan"), new SocialDelta(-10, 0, 20, 0)),
                Change("alex", graph.TowardPlayer("alex"), new SocialDelta(-20, 0, 25, 10))
            }, Player);
            var samBefore = graph.TowardPlayer("sam");

            var reports = log.Spread(graph, new[] { "morgan", "sam", "alex" }, Tuning());

            var toSam = reports.Single(r => r.ListenerId == "sam");
            Assert.That(toSam.TellerId, Is.EqualTo("morgan"), "Sam trusts Morgan (80) more than Alex (50)");
            // morgan's fear +20 × strength 0.5 × trust 0.8 = +8
            Assert.That(graph.TowardPlayer("sam").Fear - samBefore.Fear, Is.EqualTo(8).Within(0.01f));
            Assert.That(reports.Any(r => r.ListenerId == "morgan" || r.ListenerId == "alex"), Is.False, "witnesses aren't told what they saw");
        }

        [Test]
        public void GossipIsToldOncePerListenerAndCappedPerEvening()
        {
            var graph = NewGraph();
            var log = new GossipLog();
            for (int i = 1; i <= 3; i++)
            {
                var e = new SocialEvent(i, SocialEventKind.Shove, Player, "alex", "", new[] { "alex" });
                log.Record(e, new[] { Change("alex", graph.TowardPlayer("alex"), new SocialDelta(0, 0, 10 * i, 0)) }, Player);
            }
            var tuning = Tuning();

            var first = log.Spread(graph, new[] { "alex", "sam" }, tuning);
            var second = log.Spread(graph, new[] { "alex", "sam" }, tuning);
            var third = log.Spread(graph, new[] { "alex", "sam" }, tuning);

            Assert.That(first.Count, Is.EqualTo(tuning.GossipMaxPerListener));
            Assert.That(first[0].Sequence, Is.EqualTo(3), "biggest act first");
            Assert.That(second.Count, Is.EqualTo(1));
            Assert.That(third, Is.Empty);
        }

        [Test]
        public void SmallActsAndDistrustedTellersDontSpread()
        {
            var graph = NewGraph();
            graph.Set("sam", "alex", new RelationshipValues(10, 50, 0, 0));
            var log = new GossipLog();
            var big = new SocialEvent(1, SocialEventKind.Shove, Player, "alex", "", new[] { "alex", "priya" });
            log.Record(big, new[]
            {
                Change("alex", graph.TowardPlayer("alex"), new SocialDelta(0, 0, 30, 0)),
                Change("priya", graph.TowardPlayer("priya"), new SocialDelta(0, 0, 2, 0))
            }, Player);

            var reports = log.Spread(graph, new[] { "alex", "priya", "sam" }, Tuning());

            Assert.That(reports.Any(r => r.ListenerId == "sam"), Is.False, "Sam distrusts Alex, and Priya barely reacted");
        }

        [Test]
        public void OnlyThePlayersActsAreRecorded()
        {
            var graph = NewGraph();
            var log = new GossipLog();
            var npcShove = new SocialEvent(1, SocialEventKind.Shove, "morgan", "sam", "", new[] { "sam" });
            log.Record(npcShove, new[] { Change("sam", graph.Get("sam", "morgan"), new SocialDelta(0, 0, 20, 0), "morgan") }, Player);
            Assert.That(log.Acts, Is.Empty);
        }

        // ---------- Campfire ----------

        [Test]
        public void EveningRunsFearDecayThenGossip()
        {
            var graph = NewGraph();
            graph.Set("sam", Player, new RelationshipValues(50, 50, 90, 0));
            var log = new GossipLog();

            var report = Campfire.RunEvening(graph, new[] { "sam", "morgan" }, log, Tuning());

            var sam = report.TowardPlayer["sam"];
            Assert.That(sam.after.Fear, Is.EqualTo(80).Within(0.01f), "20% of fear above 40 turns into anger");
            Assert.That(sam.after.Anger - sam.before.Anger, Is.EqualTo(10).Within(0.01f));
            Assert.That(report.Gossip, Is.Empty);
        }

        [Test]
        public void GossipLineNamesTellerListenerAndAct()
        {
            var graph = NewGraph();
            var report = new GossipReport("morgan", "sam", 1, "[shoves alex]", SocialDelta.Zero);
            Assert.That(Campfire.Describe(report, graph, "Jo"), Is.EqualTo("Morgan tells Sam that Jo shoves Alex."));
        }

        // ---------- Multi-trip job ----------

        [Test]
        public void LogTripsNeedTwoBodiesAndCompleteInOrder()
        {
            var job = new MultiTripJob(DayTwoContent.SignJobId, 3, 2, 10);
            var completed = new List<int>();
            job.TripCompleted += completed.Add;
            var alone = new Dictionary<string, float> { [Player] = 1 };
            var pair = new Dictionary<string, float> { [Player] = 1, ["sam"] = 1 };

            job.Tick(5, alone, Player);
            Assert.That(job.Progress, Is.EqualTo(0));

            for (int i = 0; i < 20; i++) job.Tick(1, pair, Player);
            Assert.That(completed, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(job.CompletedTrips, Is.EqualTo(2));
            Assert.That(job.IsComplete, Is.False);

            for (int i = 0; i < 10; i++) job.Tick(1, pair, Player);
            Assert.That(job.IsComplete, Is.True);
            Assert.That(job.Current, Is.Null);
        }

        [Test]
        public void LeadershipIsJudgedAcrossTrips()
        {
            var tuning = new SocialTuning { JobReportIntervalSeconds = 10 };
            var job = new MultiTripJob("j", 3, 2, 5);
            var npcsOnly = new Dictionary<string, float> { ["sam"] = 1, ["morgan"] = 1 };
            for (int i = 0; i < 10; i++) job.Tick(1, npcsOnly, Player);
            Assert.That(job.CompletedTrips, Is.EqualTo(2));
            Assert.That(job.TakeLeadershipReport(tuning), Is.EqualTo(SocialEventKind.LeadFromBack));
        }

        // ---------- Search and presets ----------

        [Test]
        public void SearchingTheStashIsASocialActTheOwnerCanCatch()
        {
            var stash = DayTwoContent.SearchSpots().Single(s => s.Id == "snack_stash");
            var e = stash.ToEvent(7, Player, new[] { "alex", "sam" });
            Assert.That(e.Kind, Is.EqualTo(SocialEventKind.Search));
            Assert.That(e.TargetId, Is.EqualTo("alex"));
            Assert.That(e.Describe(), Is.EqualTo("[searches alex's snack stash]"));
            Assert.That(stash.ClueId, Is.EqualTo(Evidence.Multitool));
            Assert.That(stash.CaughtBy(e.WitnessIds), Is.True);
            Assert.That(stash.CaughtBy(new[] { "sam" }), Is.False);
            Assert.That(Perception.Perceives(new Observer("alex", 15, true), SocialEventKind.Search, new SocialTuning()), Is.True,
                "searching is seen, like any physical act, not heard");
        }

        [Test]
        public void PresetSetsCluesValuesAndThePlayersSecret()
        {
            var graph = NewGraph();
            var inventory = new EvidenceInventory();
            var preset = DayTwoContent.Presets().Single(p => p.Id == "day2_respected");

            preset.Apply(graph, inventory, Evidence.All());

            Assert.That(inventory.Has(Evidence.CutRope) && inventory.Has(Evidence.GregsPhone), Is.True);
            Assert.That(graph.TowardPlayer("sam").Trust, Is.EqualTo(66));
            Assert.That(graph.ShownEvidence("alex"), Does.Contain(Evidence.GregsPhone));
            Assert.That(graph.KnowsPlayerSecret("alex"), Is.True);
            Assert.That(graph.KnowsPlayerSecret("morgan"), Is.False);
        }

        [Test]
        public void DayTwoContentIsConsistent()
        {
            Assert.That(DayTwoContent.AgendaFit("sam"), Is.EqualTo(1));
            Assert.That(DayTwoContent.AgendaFit("alex"), Is.EqualTo(-1));
            Assert.That(() => new BeatScheduler(DayTwoContent.MorningBeats().Append(DayTwoContent.CampfireOpener(1)).Append(DayTwoContent.CampfireOpener(2))), Throws.Nothing);
            var clueIds = Evidence.All().Select(c => c.Id).ToList();
            Assert.That(DayTwoContent.SearchSpots().All(s => clueIds.Contains(s.ClueId)), Is.True);
            foreach (var preset in DayTwoContent.Presets())
                Assert.That(preset.ClueIds.All(clueIds.Contains), Is.True, preset.Id);
            Assert.That(DayTwoContent.DayNotifications().Max(n => n.Seconds), Is.LessThan(new SocialTuning().DayTwoSunsetSeconds));
        }

        // ---------- Run ledger (ending receipt) ----------

        [Test]
        public void ReceiptShowsStartToEndAndTheBiggestInfluencePerNpc()
        {
            var graph = NewGraph();
            var ledger = new RunLedger();
            ledger.Begin(graph, 1);
            var samStart = graph.TowardPlayer("sam");

            var praise = new SocialEvent(1, SocialEventKind.Dialogue, Player, "sam", "Good work, Sam.", new[] { "sam" });
            var c1 = Change("sam", graph.TowardPlayer("sam"), new SocialDelta(5, 3, 0, 0));
            graph.Set("sam", Player, c1.After);
            ledger.RecordEvent(praise, new[] { c1 }, Player);

            ledger.Day = 2;
            var shove = new SocialEvent(2, SocialEventKind.Shove, Player, "morgan", "", new[] { "sam", "morgan" });
            var c2 = Change("sam", graph.TowardPlayer("sam"), new SocialDelta(-10, 0, 25, 0));
            graph.Set("sam", Player, c2.After);
            ledger.RecordEvent(shove, new[] { c2 }, Player);
            ledger.RecordNpcAct("sam", "kept their distance from you");
            ledger.RecordClue(Evidence.All().First(), Player);
            ledger.RecordClue(Evidence.All().First(), Player);

            var receipt = ledger.BuildReceipt(graph);
            var sam = receipt.Npcs.Single(n => n.NpcId == "sam");

            Assert.That(sam.Start.Trust, Is.EqualTo(samStart.Trust));
            Assert.That(sam.End.Fear, Is.EqualTo(samStart.Fear + 25).Within(0.01f));
            Assert.That(sam.BiggestInfluence.Summary, Is.EqualTo("[shoves morgan]"));
            Assert.That(sam.BiggestInfluence.Day, Is.EqualTo(2));
            Assert.That(sam.Did.Single().Summary, Is.EqualTo("kept their distance from you"));
            Assert.That(receipt.PlayerHighlights.Select(h => h.Summary), Is.EqualTo(new[] { "said: \"Good work, Sam.\"", "[shoves morgan]" }), "in the order they happened");
            Assert.That(receipt.CluesFound.Count, Is.EqualTo(1));
        }

        [Test]
        public void LedgerMarksFearLiesAndRecordsNpcPhysicalActs()
        {
            var graph = NewGraph();
            var ledger = new RunLedger();
            ledger.Begin(graph, 2);
            var fact = TeamBuildingCast.Sam().Facts.First();
            ledger.RecordFact("sam", new FactReveal(fact, RevealKind.FearLie, "Whatever you say."));
            ledger.RecordFact("sam", new FactReveal(fact, RevealKind.FearLie, "Whatever you say."));
            ledger.RecordEvent(new SocialEvent(1, SocialEventKind.Shove, "morgan", Player, "", new[] { "sam" }), null, Player);
            ledger.RecordEvent(new SocialEvent(2, SocialEventKind.Dialogue, "morgan", Player, "Back off.", new[] { "sam" }), null, Player);

            var receipt = ledger.BuildReceipt(graph);

            Assert.That(receipt.Npcs.Single(n => n.NpcId == "sam").Told.Single().Summary, Is.EqualTo("[lie] Whatever you say."));
            Assert.That(receipt.Npcs.Single(n => n.NpcId == "morgan").Did.Single().Summary, Is.EqualTo("[shoves player]"));
        }
    }
}
