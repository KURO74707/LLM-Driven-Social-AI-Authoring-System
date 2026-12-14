using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>Something the player did that at least one NPC saw or heard, with how it moved each witness.</summary>
    public sealed class WitnessedAct
    {
        public int Sequence { get; }
        public SocialEventKind Kind { get; }
        public string TargetId { get; }
        /// <summary>Short retelling, e.g. "[shoves sam]" or "said: \"Morgan did it.\"".</summary>
        public string Summary { get; }
        /// <summary>Each witness's change toward the player from this act.</summary>
        public IReadOnlyDictionary<string, SocialDelta> WitnessChanges { get; }

        public WitnessedAct(int sequence, SocialEventKind kind, string targetId, string summary, IReadOnlyDictionary<string, SocialDelta> witnessChanges)
        {
            Sequence = sequence;
            Kind = kind;
            TargetId = targetId;
            Summary = summary ?? string.Empty;
            WitnessChanges = witnessChanges ?? new Dictionary<string, SocialDelta>();
        }
    }

    /// <summary>One NPC retelling an act to another at the campfire.</summary>
    public sealed class GossipReport
    {
        public string TellerId { get; }
        public string ListenerId { get; }
        public int Sequence { get; }
        public string Summary { get; }
        /// <summary>The change applied to the listener's feelings toward the player.</summary>
        public SocialDelta Applied { get; }

        public GossipReport(string tellerId, string listenerId, int sequence, string summary, SocialDelta applied)
        {
            TellerId = tellerId;
            ListenerId = listenerId;
            Sequence = sequence;
            Summary = summary;
            Applied = applied;
        }
    }

    /// <summary>
    /// "Witnesses matter": what the player does in front of some NPCs reaches the others secondhand, at the
    /// campfire, weighted by how much the listener trusts the teller. Record every scored player event during
    /// the day; call <see cref="Spread"/> once per evening. Each act is retold to a given listener at most once.
    /// </summary>
    public sealed class GossipLog
    {
        private readonly List<WitnessedAct> acts = new List<WitnessedAct>();
        private readonly HashSet<(int sequence, string listener)> told = new HashSet<(int, string)>();

        public IReadOnlyList<WitnessedAct> Acts => acts;

        public void Record(WitnessedAct act)
        {
            if (act != null && act.WitnessChanges.Count > 0) acts.Add(act);
        }

        /// <summary>
        /// Records a scored event: keeps only the player's acts and each witness's change toward the player.
        /// <paramref name="changes"/> is what the Director applied (SocialDirector.Evaluated).
        /// </summary>
        public void Record(SocialEvent e, IEnumerable<AppliedChange> changes, string playerId)
        {
            if (e == null || e.ActorId != playerId) return;
            var deltas = new Dictionary<string, SocialDelta>(StringComparer.Ordinal);
            foreach (var c in changes ?? Enumerable.Empty<AppliedChange>())
            {
                if (c.SubjectId != playerId || !e.WitnessIds.Contains(c.ObserverId)) continue;
                var d = new SocialDelta(c.After.Trust - c.Before.Trust, c.After.Respect - c.Before.Respect,
                    c.After.Fear - c.Before.Fear, c.After.Anger - c.Before.Anger);
                deltas[c.ObserverId] = deltas.TryGetValue(c.ObserverId, out var prior) ? Sum(prior, d) : d;
            }
            string summary = e.IsWords ? "said: \"" + e.Content + "\"" : e.Describe();
            Record(new WitnessedAct(e.Sequence, e.Kind, e.TargetId, summary, deltas));
        }

        /// <summary>
        /// Evening gossip among the NPCs at the fire. For every act a present NPC didn't witness, the present
        /// witness they trust most retells it, if the listener trusts them at least GossipMinTrust and the act moved
        /// that witness at least GossipMinChange. The listener feels the witness's change × GossipStrength × trust/100.
        /// Biggest acts first; each listener hears at most GossipMaxPerListener stories per evening.
        /// </summary>
        public IReadOnlyList<GossipReport> Spread(SocialGraph graph, IEnumerable<string> presentNpcIds, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var present = presentNpcIds.Where(graph.IsNpc).Distinct().ToList();
            var planned = new List<GossipReport>();
            var heard = present.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);

            foreach (var act in acts.OrderByDescending(a => a.WitnessChanges.Values.Max(Magnitude)).ThenBy(a => a.Sequence))
                foreach (var listener in present)
                {
                    if (heard[listener] >= tuning.GossipMaxPerListener) continue;
                    if (act.WitnessChanges.ContainsKey(listener) || told.Contains((act.Sequence, listener))) continue;
                    var teller = present
                        .Where(id => id != listener && act.WitnessChanges.TryGetValue(id, out var d) && Magnitude(d) >= tuning.GossipMinChange)
                        .OrderByDescending(id => graph.Get(listener, id).Trust).ThenBy(id => id, StringComparer.Ordinal)
                        .FirstOrDefault();
                    if (teller == null) continue;
                    float trust = graph.Get(listener, teller).Trust;
                    if (trust < tuning.GossipMinTrust) continue;
                    var applied = act.WitnessChanges[teller].Scaled(tuning.GossipStrength * trust / 100f);
                    planned.Add(new GossipReport(teller, listener, act.Sequence, act.Summary, applied));
                    told.Add((act.Sequence, listener));
                    heard[listener]++;
                }

            foreach (var report in planned) graph.Apply(report.ListenerId, graph.PlayerId, report.Applied);
            return planned;
        }

        /// <summary>The largest single value change.</summary>
        public static float Magnitude(SocialDelta d) =>
            Math.Max(Math.Max(Math.Abs(d.Trust), Math.Abs(d.Respect)), Math.Max(Math.Abs(d.Fear), Math.Abs(d.Anger)));

        private static SocialDelta Sum(SocialDelta a, SocialDelta b) =>
            new SocialDelta(a.Trust + b.Trust, a.Respect + b.Respect, a.Fear + b.Fear, a.Anger + b.Anger);
    }
}
