using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>What the team needs to get through a day on the island.</summary>
    public enum Supply { Food, Water, Materials, Firewood }

    /// <summary>
    /// A place on the island where someone can gather supplies (hold E). NPCs are sent to spots too, so where
    /// people go is information. A spot can belong to someone (Alex's snack stash): taking from it is a
    /// <see cref="SocialEventKind.Search"/> on the owner, and it may also hold a clue.
    /// </summary>
    public sealed class ForageSpot
    {
        public string Id { get; }
        public Supply Supply { get; }
        /// <summary>Units the spot gives per day. It refills the next morning.</summary>
        public int Yield { get; }
        /// <summary>Short noun for prompts and events: "spring", "snack stash".</summary>
        public string Noun { get; }
        /// <summary>Null for the island's own spots (spring, coconut grove, wreck).</summary>
        public string OwnerId { get; }
        /// <summary>Optional clue found the first time the player gathers here (C1 at the lookout, C3 in the stash).</summary>
        public string ClueId { get; }
        /// <summary>Key item needed to gather here (lagoon fishing needs the fishing line). Null = none.</summary>
        public string RequiredItemId { get; }
        /// <summary>False for finite spots (wreck cans): Yield is for the whole run and never refills.</summary>
        public bool RefillsDaily { get; }

        public ForageSpot(string id, Supply supply, int yield, string noun, string ownerId = null, string clueId = null,
            string requiredItemId = null, bool refillsDaily = true)
        {
            RefillsDaily = refillsDaily;
            RequiredItemId = string.IsNullOrWhiteSpace(requiredItemId) ? null : requiredItemId;
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A spot needs an id.", nameof(id));
            Id = id;
            Supply = supply;
            Yield = Math.Max(0, yield);
            Noun = string.IsNullOrWhiteSpace(noun) ? id : noun;
            OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
            ClueId = string.IsNullOrWhiteSpace(clueId) ? null : clueId;
        }

        /// <summary>Taking from someone's own spot is searching their things.</summary>
        public bool IsPrivate => OwnerId != null;

        /// <summary>The Search event for gathering here (witnesses by sight, from PerceptionService). Null for public spots.</summary>
        public SocialEvent ToSearchEvent(int sequence, string actorId, IEnumerable<string> witnesses) =>
            IsPrivate ? new SocialEvent(sequence, SocialEventKind.Search, actorId, OwnerId, Noun, witnesses) : null;
    }

    /// <summary>
    /// The team's shared supplies, plus who brought what ("Alex brought back nothing all day"). One stash for the
    /// whole run; it carries between days in RunState.
    /// </summary>
    public sealed class SupplyStash
    {
        private readonly Dictionary<Supply, int> counts = new Dictionary<Supply, int>();
        private readonly Dictionary<(string actor, int day), int> brought = new Dictionary<(string, int), int>();
        private readonly Dictionary<string, int> takenToday = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> takenForGood = new Dictionary<string, int>(StringComparer.Ordinal);

        public SupplyStash(int food = 0, int water = 0, int materials = 0, int firewood = 0)
        {
            counts[Supply.Food] = Math.Max(0, food);
            counts[Supply.Water] = Math.Max(0, water);
            counts[Supply.Materials] = Math.Max(0, materials);
            counts[Supply.Firewood] = Math.Max(0, firewood);
        }

        public int Count(Supply supply) => counts[supply];

        /// <summary>Units still at a spot (today, or for the whole run if it doesn't refill).</summary>
        public int Remaining(ForageSpot spot)
        {
            if (spot == null) return 0;
            var taken = spot.RefillsDaily ? takenToday : takenForGood;
            return Math.Max(0, spot.Yield - (taken.TryGetValue(spot.Id, out var n) ? n : 0));
        }

        /// <summary>
        /// Gathers one unit from a spot into the stash. False if the spot is empty today, or it needs a key item that
        /// <paramref name="items"/> doesn't hold (the gatherer's group must have it: lagoon fishing needs the line).
        /// </summary>
        public bool Gather(ForageSpot spot, string actorId, int day, KeyItemBag items = null)
        {
            if (Remaining(spot) <= 0) return false;
            if (spot.RequiredItemId != null && (items == null || !items.Has(spot.RequiredItemId))) return false;
            var taken = spot.RefillsDaily ? takenToday : takenForGood;
            taken[spot.Id] = (taken.TryGetValue(spot.Id, out var n) ? n : 0) + 1;
            Add(spot.Supply, 1, actorId, day);
            return true;
        }

        public void Add(Supply supply, int amount, string actorId, int day)
        {
            if (amount <= 0) return;
            counts[supply] += amount;
            if (!string.IsNullOrWhiteSpace(actorId)) brought[(actorId, day)] = BroughtBy(actorId, day) + amount;
        }

        public bool TryTake(Supply supply, int amount)
        {
            if (amount < 0 || counts[supply] < amount) return false;
            counts[supply] -= amount;
            return true;
        }

        /// <summary>Units this actor added to the stash on that day.</summary>
        public int BroughtBy(string actorId, int day) => brought.TryGetValue((actorId ?? string.Empty, day), out var n) ? n : 0;

        /// <summary>Call each morning: spots refill (except finite ones). The stash itself carries over.</summary>
        public void NewDay() => takenToday.Clear();
    }

    /// <summary>The company app's daily target ("Hydration KPI: 5 units 🙂"), checked at sunset.</summary>
    public sealed class DailyQuota
    {
        public int Food { get; }
        public int Water { get; }
        public int Materials { get; }
        public int Firewood { get; }

        public DailyQuota(int food, int water, int materials, int firewood = 0)
        {
            Food = Math.Max(0, food);
            Water = Math.Max(0, water);
            Materials = Math.Max(0, materials);
            Firewood = Math.Max(0, firewood);
        }

        public int Target(Supply supply) =>
            supply == Supply.Food ? Food : supply == Supply.Water ? Water : supply == Supply.Firewood ? Firewood : Materials;

        /// <summary>
        /// The targets the stash missed. Each miss costs the leader <see cref="SocialTuning.QuotaMissRespect"/> and adds
        /// <see cref="SocialTuning.QuotaMissAnger"/> with every NPC; applied to the graph.
        /// </summary>
        public IReadOnlyList<Supply> CheckAtSunset(SupplyStash stash, SocialGraph graph, SocialTuning tuning)
        {
            if (stash == null) throw new ArgumentNullException(nameof(stash));
            tuning = tuning ?? new SocialTuning();
            var missed = ((Supply[])Enum.GetValues(typeof(Supply))).Where(s => stash.Count(s) < Target(s)).ToList();
            if (graph != null && missed.Count > 0)
            {
                var d = new SocialDelta(0, -tuning.QuotaMissRespect * missed.Count, 0, tuning.QuotaMissAnger * missed.Count);
                foreach (var npc in graph.Npcs) graph.Apply(npc.Id, graph.PlayerId, d);
            }
            return missed;
        }
    }

    /// <summary>How the evening fire went, for the campfire scene.</summary>
    public sealed class FireResult
    {
        public bool Lit { get; }
        /// <summary>Debrief lines for this evening (fewer on a cold night: people go to bed early).</summary>
        public int LineBudget { get; }
        /// <summary>Change toward the player per present NPC (empty when the fire was lit).</summary>
        public IReadOnlyDictionary<string, SocialDelta> Applied { get; }

        public FireResult(bool lit, int lineBudget, IReadOnlyDictionary<string, SocialDelta> applied)
        {
            Lit = lit;
            LineBudget = lineBudget;
            Applied = applied;
        }
    }

    /// <summary>The campfire burns firewood. Light it when the player sits down, before dinner.</summary>
    public static class CampfireFuel
    {
        /// <summary>
        /// Takes <see cref="SocialTuning.CampfireFirewood"/> from the stash and lights the fire. Without enough wood the
        /// night is cold: the wood isn't used, every present NPC gets Anger +ColdNightAnger and Respect −ColdNightRespect,
        /// and the debrief has ColdNightLinePenalty fewer lines.
        /// </summary>
        public static FireResult Light(SupplyStash stash, SocialGraph graph, IEnumerable<string> presentNpcIds, SocialTuning tuning)
        {
            if (stash == null) throw new ArgumentNullException(nameof(stash));
            tuning = tuning ?? new SocialTuning();
            var applied = new Dictionary<string, SocialDelta>(StringComparer.Ordinal);
            if (stash.TryTake(Supply.Firewood, tuning.CampfireFirewood))
                return new FireResult(true, tuning.CampfireLineBudget, applied);
            var d = new SocialDelta(0, -tuning.ColdNightRespect, 0, tuning.ColdNightAnger);
            if (graph != null)
                foreach (var id in (presentNpcIds ?? graph.Npcs.Select(n => n.Id)).Where(graph.IsNpc).Distinct())
                {
                    graph.Apply(id, graph.PlayerId, d);
                    applied[id] = d;
                }
            return new FireResult(false, Math.Max(0, tuning.CampfireLineBudget - tuning.ColdNightLinePenalty), applied);
        }
    }

    /// <summary>What happened to one NPC at dinner.</summary>
    public sealed class RationResult
    {
        public string NpcId { get; }
        public bool Fed { get; }
        /// <summary>Left out although a ration was left over: the leader chose to starve them.</summary>
        public bool OnPurpose { get; }
        public SocialDelta Applied { get; }

        public RationResult(string npcId, bool fed, bool onPurpose, SocialDelta applied)
        {
            NpcId = npcId;
            Fed = fed;
            OnPurpose = onPurpose;
            Applied = applied;
        }
    }

    /// <summary>
    /// Dinner at the campfire: the player chooses who gets a ration (1 food + 1 water). The Respect vs Fear choice in
    /// its plainest form: share fairly, reward loyalty, or starve a troublemaker in front of everyone.
    /// </summary>
    public static class Rationing
    {
        /// <summary>Whole rations in the stash.</summary>
        public static int Rations(SupplyStash stash) => stash == null ? 0 : Math.Min(stash.Count(Supply.Food), stash.Count(Supply.Water));

        /// <summary>
        /// Serves the chosen NPCs in order, then the player if <paramref name="playerEats"/>, taking rations from the
        /// stash, and applies the reactions toward the player:
        /// fed → Trust +RationFedTrust; not fed → Trust −RationSkippedTrust, Anger +RationSkippedAnger;
        /// not chosen while a ration was still left after serving → also Fear +RationDeliberateFear, and every other
        /// NPC present gets Fear +RationWitnessFear per person starved on purpose; the player going without while
        /// anyone is unfed → everyone present Respect +RationLeaderSacrificeRespect.
        /// </summary>
        public static IReadOnlyList<RationResult> Serve(SocialGraph graph, SupplyStash stash, IEnumerable<string> presentNpcIds,
            IEnumerable<string> chosenNpcIds, bool playerEats, SocialTuning tuning)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (stash == null) throw new ArgumentNullException(nameof(stash));
            tuning = tuning ?? new SocialTuning();
            var present = (presentNpcIds ?? graph.Npcs.Select(n => n.Id)).Where(graph.IsNpc).Distinct().ToList();
            var chosen = new HashSet<string>(chosenNpcIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);

            var fed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in (chosenNpcIds ?? Enumerable.Empty<string>()).Where(present.Contains).Distinct())
                if (TakeRation(stash)) fed.Add(id);
            if (playerEats) TakeRation(stash);

            bool leftOver = Rations(stash) > 0;
            var onPurpose = new HashSet<string>(present.Where(id => !chosen.Contains(id) && leftOver), StringComparer.Ordinal);
            bool anyoneUnfed = present.Any(id => !fed.Contains(id));

            var results = new List<RationResult>();
            foreach (var id in present)
            {
                var d = fed.Contains(id)
                    ? new SocialDelta(tuning.RationFedTrust, 0, 0, 0)
                    : new SocialDelta(-tuning.RationSkippedTrust, 0, onPurpose.Contains(id) ? tuning.RationDeliberateFear : 0, tuning.RationSkippedAnger);
                int othersStarved = onPurpose.Count(other => other != id);
                float respect = !playerEats && anyoneUnfed ? tuning.RationLeaderSacrificeRespect : 0;
                d = new SocialDelta(d.Trust, d.Respect + respect, d.Fear + tuning.RationWitnessFear * othersStarved, d.Anger);
                graph.Apply(id, graph.PlayerId, d);
                results.Add(new RationResult(id, fed.Contains(id), onPurpose.Contains(id), d));
            }
            return results;
        }

        private static bool TakeRation(SupplyStash stash)
        {
            if (Rations(stash) <= 0) return false;
            stash.TryTake(Supply.Food, 1);
            stash.TryTake(Supply.Water, 1);
            return true;
        }
    }
}
