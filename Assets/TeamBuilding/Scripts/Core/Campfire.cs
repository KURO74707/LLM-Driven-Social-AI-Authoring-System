using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>What changed when the group settled at the fire, for the debrief log and the F1 panel.</summary>
    public sealed class EveningReport
    {
        public IReadOnlyList<GossipReport> Gossip { get; }
        /// <summary>Each present NPC's feelings toward the player before and after the evening rules ran.</summary>
        public IReadOnlyDictionary<string, (RelationshipValues before, RelationshipValues after)> TowardPlayer { get; }

        public EveningReport(IReadOnlyList<GossipReport> gossip,
            IReadOnlyDictionary<string, (RelationshipValues before, RelationshipValues after)> towardPlayer)
        {
            Gossip = gossip;
            TowardPlayer = towardPlayer;
        }
    }

    /// <summary>
    /// The evening campfire (after Day 1 and Day 2). When the player sits down, the evening rules run once, in this
    /// order: fear turns into anger, gossip spreads what people saw today, then opinions drift toward the
    /// higher-status NPCs (so gossip told to Morgan also reaches the people who follow Morgan). Then the player gets
    /// <see cref="SocialTuning.CampfireLineBudget"/> lines, and everyone at the fire witnesses every line.
    /// </summary>
    public static class Campfire
    {
        public static EveningReport RunEvening(SocialGraph graph, IEnumerable<string> presentNpcIds, GossipLog gossip, SocialTuning tuning)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            tuning = tuning ?? new SocialTuning();
            var present = (presentNpcIds ?? graph.Npcs.Select(n => n.Id)).Where(graph.IsNpc).Distinct().ToList();
            var before = present.ToDictionary(id => id, graph.TowardPlayer, StringComparer.Ordinal);

            SocialRules.ApplyEveningFearDecay(graph, tuning);
            var reports = gossip?.Spread(graph, present, tuning) ?? new GossipReport[0];
            SocialRules.ApplyStatusSpread(graph, present, tuning);

            var changes = present.ToDictionary(id => id, id => (before[id], graph.TowardPlayer(id)), StringComparer.Ordinal);
            return new EveningReport(reports, changes);
        }

        /// <summary>A debrief line for a gossip report, e.g. "Morgan tells Sam you shoved Alex."</summary>
        public static string Describe(GossipReport report, SocialGraph graph, string playerName)
        {
            string teller = graph.GetNpc(report.TellerId).DisplayName;
            string listener = graph.GetNpc(report.ListenerId).DisplayName;
            string what = report.Summary;
            foreach (var npc in graph.Npcs) what = what.Replace(npc.Id, npc.DisplayName);
            what = what.TrimStart('[').TrimEnd(']');
            return $"{teller} tells {listener} that {(string.IsNullOrWhiteSpace(playerName) ? "you" : playerName)} {what}.";
        }
    }

    /// <summary>
    /// A job done in several trips (Day 2: carry logs from the pile to the SOS sign). Each trip is its own
    /// <see cref="JobState"/> needing <c>bodiesPerTrip</c>; leadership is judged across the whole job.
    /// </summary>
    public sealed class MultiTripJob
    {
        private readonly List<JobState> trips = new List<JobState>();
        private readonly JobState leadership;

        public string Id { get; }
        public int TotalTrips => trips.Count;
        public int CompletedTrips => trips.Count(t => t.IsComplete);
        public bool IsComplete => CompletedTrips == TotalTrips;
        /// <summary>The trip being carried now, or null when every trip is done.</summary>
        public JobState Current => trips.FirstOrDefault(t => !t.IsComplete);
        /// <summary>0-1 across all trips, for the HUD.</summary>
        public float Progress => trips.Sum(t => t.Progress) / TotalTrips;
        public IReadOnlyCollection<string> EverContributed => trips.SelectMany(t => t.EverContributed).Distinct().ToList();
        public float PlayerShare => leadership.PlayerShare;

        /// <summary>Raised when a trip finishes, with its index (0-based).</summary>
        public event Action<int> TripCompleted;

        public MultiTripJob(string id, int tripCount, int bodiesPerTrip, float secondsPerTrip)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A job needs an id.", nameof(id));
            Id = id;
            for (int i = 0; i < Math.Max(1, tripCount); i++) trips.Add(new JobState($"{id}_{i + 1}", bodiesPerTrip, secondsPerTrip));
            leadership = new JobState(id + "_leadership", 1, float.MaxValue);
        }

        /// <summary>
        /// Same contract as <see cref="JobState.Tick"/>. Call every frame while the job is on, including while people
        /// walk back to the pile (pass whoever is carrying, or nobody): standing around still counts against the player.
        /// </summary>
        public void Tick(float deltaSeconds, IReadOnlyDictionary<string, float> contributors, string playerId)
        {
            if (IsComplete || deltaSeconds <= 0) return;
            leadership.Tick(deltaSeconds, contributors, playerId);
            var trip = Current;
            int index = trips.IndexOf(trip);
            trip.Tick(deltaSeconds, contributors, playerId);
            if (trip.IsComplete) TripCompleted?.Invoke(index);
        }

        public SocialEventKind? TakeLeadershipReport(SocialTuning tuning, bool force = false) => leadership.TakeLeadershipReport(tuning, force);
    }
}
