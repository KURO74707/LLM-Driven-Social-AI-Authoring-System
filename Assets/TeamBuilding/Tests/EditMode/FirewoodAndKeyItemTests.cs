using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class FirewoodAndKeyItemTests
    {
        private const string Player = "player";
        private static SocialGraph NewGraph() => new SocialGraph(Player, TeamBuildingCast.CoreCast());

        [Test]
        public void FirewoodCountsTowardTheQuota()
        {
            var graph = NewGraph();
            var stash = new SupplyStash(food: 4, water: 4, materials: 1, firewood: 1);
            var missed = new DailyQuota(4, 4, 1, firewood: 3).CheckAtSunset(stash, graph, null);
            Assert.That(missed, Is.EquivalentTo(new[] { Supply.Firewood }));
        }

        [Test]
        public void ALitFireBurnsWoodAndKeepsTheFullDebrief()
        {
            var graph = NewGraph();
            var t = new SocialTuning();
            var stash = new SupplyStash(firewood: 5);
            var before = graph.TowardPlayer("sam");
            var fire = CampfireFuel.Light(stash, graph, new[] { "sam", "morgan" }, t);
            Assert.That(fire.Lit, Is.True);
            Assert.That(fire.LineBudget, Is.EqualTo(t.CampfireLineBudget));
            Assert.That(stash.Count(Supply.Firewood), Is.EqualTo(5 - t.CampfireFirewood));
            Assert.That(graph.TowardPlayer("sam").Anger, Is.EqualTo(before.Anger));
        }

        [Test]
        public void AColdNightCostsTheLeaderAndShortensTheDebrief()
        {
            var graph = NewGraph();
            var t = new SocialTuning();
            var stash = new SupplyStash(firewood: 2);
            var before = graph.TowardPlayer("sam");
            var fire = CampfireFuel.Light(stash, graph, new[] { "sam", "morgan" }, t);
            Assert.That(fire.Lit, Is.False);
            Assert.That(fire.LineBudget, Is.EqualTo(t.CampfireLineBudget - t.ColdNightLinePenalty));
            Assert.That(stash.Count(Supply.Firewood), Is.EqualTo(2), "not enough wood is not burned");
            Assert.That(graph.TowardPlayer("sam").Anger - before.Anger, Is.EqualTo(t.ColdNightAnger).Within(0.01f));
            Assert.That(fire.Applied.Keys, Is.EquivalentTo(new[] { "sam", "morgan" }));
        }

        [Test]
        public void LagoonFishingNeedsTheFishingLine()
        {
            var stash = new SupplyStash();
            var lagoon = new ForageSpot("lagoon_fishing", Supply.Food, 4, "lagoon", requiredItemId: KeyItems.FishingLine);
            var bag = new KeyItemBag();
            Assert.That(stash.Gather(lagoon, Player, 1, bag), Is.False);
            bag.Add(KeyItems.FishingLine);
            Assert.That(stash.Gather(lagoon, Player, 1, bag), Is.True);
            Assert.That(stash.Gather(lagoon, Player, 1, bag), Is.True, "the line isn't used up");
        }

        [Test]
        public void FiniteSpotsNeverRefill()
        {
            var stash = new SupplyStash();
            var cans = new ForageSpot("wreck_cans", Supply.Food, 2, "wreck cans", refillsDaily: false);
            stash.Gather(cans, Player, 1);
            stash.NewDay();
            Assert.That(stash.Remaining(cans), Is.EqualTo(1));
            stash.Gather(cans, Player, 2);
            stash.NewDay();
            Assert.That(stash.Gather(cans, Player, 3), Is.False);
        }

        [Test]
        public void KeyItemsAreUsedOnce()
        {
            var bag = new KeyItemBag();
            Assert.That(bag.TryUse(KeyItems.FlareGun), Is.False);
            bag.Add(KeyItems.FlareGun);
            Assert.That(KeyItems.FireFlare(bag, shipInSight: false), Is.False, "wasted");
            Assert.That(KeyItems.FireFlare(bag, shipInSight: true), Is.Null, "no cartridge left");
            Assert.That(bag.Add(KeyItems.FlareGun), Is.False, "a used item doesn't come back");
            Assert.That(bag.WasUsed(KeyItems.FlareGun), Is.True);
        }

        [Test]
        public void TheFirstAidKitIsAGift()
        {
            var bag = new KeyItemBag();
            Assert.That(KeyItems.UseFirstAidKit(bag, 1, Player, "sam", new[] { "sam" }), Is.Null);
            bag.Add(KeyItems.FirstAidKit);
            var e = KeyItems.UseFirstAidKit(bag, 2, Player, "sam", new[] { "sam", "priya" });
            Assert.That(e.Kind, Is.EqualTo(SocialEventKind.Give));
            Assert.That(e.TargetId, Is.EqualTo("sam"));
            Assert.That(bag.Has(KeyItems.FirstAidKit), Is.False);
        }

        [Test]
        public void FixingTheRadioEarnsRespectAndScaresTheCulprit()
        {
            var graph = NewGraph();
            var t = new SocialTuning();
            var bag = new KeyItemBag();
            bag.Add(KeyItems.RadioBattery);
            var sam = graph.TowardPlayer("sam");
            var alex = graph.TowardPlayer("alex");
            Assert.That(KeyItems.InstallRadioBattery(bag, graph, "alex", t), Is.True);
            Assert.That(graph.TowardPlayer("sam").Respect - sam.Respect, Is.EqualTo(t.RadioRescueRespect).Within(0.01f));
            Assert.That(graph.TowardPlayer("alex").Fear - alex.Fear, Is.EqualTo(t.RadioCulpritFear).Within(0.01f));
            Assert.That(graph.TowardPlayer("alex").Respect, Is.EqualTo(alex.Respect));
            Assert.That(KeyItems.InstallRadioBattery(bag, graph, "alex", t), Is.False);
            Assert.That(KeyItems.Get(KeyItems.RadioBattery).Evidence, Is.Not.Null, "it can be shown as evidence");
        }

        [Test]
        public void TalkingNpcsOnlySeeThePlayerInsideTheirViewCone()
        {
            var t = new SocialTuning();
            Assert.That(Candor.SeesPlayer(30, 6, true, t), Is.True);
            Assert.That(Candor.SeesPlayer(160, 6, true, t), Is.False, "behind them");
            Assert.That(Candor.SeesPlayer(30, 6, false, t), Is.False, "behind cover");
        }
    }
}
