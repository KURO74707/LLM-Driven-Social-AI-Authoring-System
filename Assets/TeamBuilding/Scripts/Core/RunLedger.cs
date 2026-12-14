using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    public enum LedgerKind { PlayerAct, NpcAct, ClueFound, FactRevealed }

    /// <summary>One line in the run's record.</summary>
    public sealed class LedgerEntry
    {
        public int Day { get; }
        public LedgerKind Kind { get; }
        public string ActorId { get; }
        public string TargetId { get; }
        public string Summary { get; }
        /// <summary>For player acts: how each NPC who saw it changed toward the player.</summary>
        public IReadOnlyDictionary<string, SocialDelta> Changes { get; }

        public LedgerEntry(int day, LedgerKind kind, string actorId, string targetId, string summary,
            IReadOnlyDictionary<string, SocialDelta> changes = null)
        {
            Day = day;
            Kind = kind;
            ActorId = actorId;
            TargetId = targetId;
            Summary = summary ?? string.Empty;
            Changes = changes ?? new Dictionary<string, SocialDelta>();
        }
    }

    /// <summary>One coworker's part of the ending receipt.</summary>
    public sealed class NpcReceipt
    {
        public string NpcId { get; }
        public RelationshipValues Start { get; }
        public RelationshipValues End { get; }
        /// <summary>The player act that moved this NPC most (by the largest single value change), or null.</summary>
        public LedgerEntry BiggestInfluence { get; }
        /// <summary>What this NPC did (shoves, walk-offs, refusals), oldest first.</summary>
        public IReadOnlyList<LedgerEntry> Did { get; }
        /// <summary>Facts this NPC told the player, oldest first.</summary>
        public IReadOnlyList<LedgerEntry> Told { get; }

        public NpcReceipt(string npcId, RelationshipValues start, RelationshipValues end, LedgerEntry biggest,
            IReadOnlyList<LedgerEntry> did, IReadOnlyList<LedgerEntry> told)
        {
            NpcId = npcId;
            Start = start;
            End = end;
            BiggestInfluence = biggest;
            Did = did;
            Told = told;
        }
    }

    /// <summary>The ending's "fact receipt": what the player did, what the NPCs did, and how the player moved each one.</summary>
    public sealed class RunReceipt
    {
        public IReadOnlyList<LedgerEntry> PlayerHighlights { get; }
        public IReadOnlyList<LedgerEntry> CluesFound { get; }
        public IReadOnlyList<NpcReceipt> Npcs { get; }

        public RunReceipt(IReadOnlyList<LedgerEntry> playerHighlights, IReadOnlyList<LedgerEntry> cluesFound, IReadOnlyList<NpcReceipt> npcs)
        {
            PlayerHighlights = playerHighlights;
            CluesFound = cluesFound;
            Npcs = npcs;
        }
    }

    /// <summary>
    /// Everything that mattered in a run, from Day 1 morning to the vote, for the ending receipt (and the
    /// portfolio: it's a readable trace of the social system at work). Record from SocialDirector.Evaluated,
    /// NPC replies, clue pickups and revealed facts. Pure bookkeeping; the receipt's wording lives in Runtime/data.
    /// </summary>
    public sealed class RunLedger
    {
        private readonly List<LedgerEntry> entries = new List<LedgerEntry>();
        private Dictionary<string, RelationshipValues> start = new Dictionary<string, RelationshipValues>(StringComparer.Ordinal);

        public int Day { get; set; } = 1;
        public IReadOnlyList<LedgerEntry> Entries => entries;

        /// <summary>Call once when Day 1 starts (after Day 0 carry-over), or after a debug preset is applied.</summary>
        public void Begin(SocialGraph graph, int day)
        {
            entries.Clear();
            Day = day;
            start = DayCarryOver.Snapshot(graph).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        }

        /// <summary>
        /// A scored event (SocialDirector.Evaluated). Player acts keep each witness's change toward the player.
        /// NPC physical acts (shove, search) are recorded as NPC acts; NPC dialogue is not (too much noise).
        /// </summary>
        public void RecordEvent(SocialEvent e, IEnumerable<AppliedChange> changes, string playerId)
        {
            if (e == null) return;
            if (e.ActorId == playerId)
            {
                var deltas = new Dictionary<string, SocialDelta>(StringComparer.Ordinal);
                foreach (var c in changes ?? Enumerable.Empty<AppliedChange>())
                {
                    if (c.SubjectId != playerId) continue;
                    var d = new SocialDelta(c.After.Trust - c.Before.Trust, c.After.Respect - c.Before.Respect,
                        c.After.Fear - c.Before.Fear, c.After.Anger - c.Before.Anger);
                    deltas[c.ObserverId] = deltas.TryGetValue(c.ObserverId, out var prior)
                        ? new SocialDelta(prior.Trust + d.Trust, prior.Respect + d.Respect, prior.Fear + d.Fear, prior.Anger + d.Anger) : d;
                }
                string summary = e.IsWords ? "said: \"" + e.Content + "\"" : e.Describe();
                entries.Add(new LedgerEntry(Day, LedgerKind.PlayerAct, playerId, e.TargetId, summary, deltas));
            }
            else if (!e.IsWords)
                entries.Add(new LedgerEntry(Day, LedgerKind.NpcAct, e.ActorId, e.TargetId, e.Describe()));
        }

        /// <summary>
        /// Something an NPC did with their body because of the player: "refused to carry logs", "walked off",
        /// "kept away from you", "kept working while you were gone". Runtime decides when it's worth a line.
        /// </summary>
        public void RecordNpcAct(string npcId, string summary, string targetId = null) =>
            entries.Add(new LedgerEntry(Day, LedgerKind.NpcAct, npcId, targetId, summary));

        public void RecordClue(ClueInfo clue, string playerId)
        {
            if (clue == null || entries.Any(x => x.Kind == LedgerKind.ClueFound && x.TargetId == clue.Id)) return;
            entries.Add(new LedgerEntry(Day, LedgerKind.ClueFound, playerId, clue.Id, clue.DisplayName));
        }

        /// <summary>A fact the NPC said (true facts and fear lies alike; the receipt marks lies).</summary>
        public void RecordFact(string npcId, FactReveal reveal)
        {
            if (reveal == null) return;
            string id = reveal.Fact.Id;
            if (entries.Any(x => x.Kind == LedgerKind.FactRevealed && x.ActorId == npcId && x.TargetId == id)) return;
            entries.Add(new LedgerEntry(Day, LedgerKind.FactRevealed, npcId, id, (reveal.IsTrue ? "" : "[lie] ") + reveal.Line));
        }

        public RunReceipt BuildReceipt(SocialGraph graph, int maxHighlights = 5)
        {
            var playerActs = entries.Where(e => e.Kind == LedgerKind.PlayerAct && e.Changes.Count > 0).ToList();
            var highlights = playerActs
                .OrderByDescending(e => e.Changes.Values.Sum(GossipLog.Magnitude))
                .Take(Math.Max(0, maxHighlights))
                .OrderBy(e => entries.IndexOf(e)).ToList();

            var npcs = graph.Npcs.Select(n =>
            {
                var from = start.TryGetValue(n.Id, out var s) ? s : graph.TowardPlayer(n.Id);
                var biggest = playerActs.Where(e => e.Changes.ContainsKey(n.Id))
                    .OrderByDescending(e => GossipLog.Magnitude(e.Changes[n.Id])).FirstOrDefault();
                var did = entries.Where(e => e.Kind == LedgerKind.NpcAct && e.ActorId == n.Id).ToList();
                var told = entries.Where(e => e.Kind == LedgerKind.FactRevealed && e.ActorId == n.Id).ToList();
                return new NpcReceipt(n.Id, from, graph.TowardPlayer(n.Id), biggest, did, told);
            }).ToList();

            return new RunReceipt(highlights, entries.Where(e => e.Kind == LedgerKind.ClueFound).ToList(), npcs);
        }
    }
}
