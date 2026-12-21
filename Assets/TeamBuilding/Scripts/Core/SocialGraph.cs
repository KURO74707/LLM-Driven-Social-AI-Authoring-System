using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>
    /// Runtime social state for N NPCs and the player: directional relationship values plus what each NPC
    /// has revealed and been shown. Pure C#, so the rules can be tested without Unity.
    /// </summary>
    public sealed class SocialGraph
    {
        private readonly Dictionary<string, NpcDefinition> npcs;
        private readonly Dictionary<(string observer, string subject), RelationshipValues> values =
            new Dictionary<(string observer, string subject), RelationshipValues>();
        private readonly Dictionary<string, HashSet<string>> revealedFacts = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> shownEvidence = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        private readonly HashSet<string> knowsPlayerSecret = new HashSet<string>(StringComparer.Ordinal);

        public string PlayerId { get; }
        public IReadOnlyCollection<NpcDefinition> Npcs => npcs.Values;
        public event Action<string, string, RelationshipValues, RelationshipValues> Changed;

        public SocialGraph(string playerId, IEnumerable<NpcDefinition> definitions, RelationshipValues? defaults = null)
        {
            if (string.IsNullOrWhiteSpace(playerId)) throw new ArgumentException("The player needs an id.", nameof(playerId));
            PlayerId = playerId;
            npcs = new Dictionary<string, NpcDefinition>(StringComparer.Ordinal);
            foreach (var npc in definitions ?? Enumerable.Empty<NpcDefinition>())
            {
                if (npc == null) continue;
                if (npc.Id == playerId) throw new ArgumentException("NPC ids must differ from the player id.");
                if (npcs.ContainsKey(npc.Id)) throw new ArgumentException($"Duplicate NPC id '{npc.Id}'.");
                npcs.Add(npc.Id, npc);
                revealedFacts[npc.Id] = new HashSet<string>(StringComparer.Ordinal);
                shownEvidence[npc.Id] = new HashSet<string>(StringComparer.Ordinal);
            }
            var start = defaults ?? RelationshipValues.Default;
            foreach (var observer in npcs.Keys)
                foreach (var subject in ActorIds)
                    if (observer != subject) values[(observer, subject)] = start;
        }

        /// <summary>The player followed by every NPC id.</summary>
        public IEnumerable<string> ActorIds => new[] { PlayerId }.Concat(npcs.Keys);

        public bool IsNpc(string id) => id != null && npcs.ContainsKey(id);
        public bool IsActor(string id) => id == PlayerId || IsNpc(id);

        public NpcDefinition GetNpc(string id) =>
            npcs.TryGetValue(id ?? string.Empty, out var npc) ? npc : throw new KeyNotFoundException($"Unknown NPC '{id}'.");

        public bool TryGetNpc(string id, out NpcDefinition npc) => npcs.TryGetValue(id ?? string.Empty, out npc);

        public RelationshipValues Get(string observerId, string subjectId)
        {
            Validate(observerId, subjectId);
            return values[(observerId, subjectId)];
        }

        public RelationshipValues TowardPlayer(string observerId) => Get(observerId, PlayerId);

        public void Set(string observerId, string subjectId, RelationshipValues next)
        {
            Validate(observerId, subjectId);
            var previous = values[(observerId, subjectId)];
            next = new RelationshipValues(next.Trust, next.Respect, next.Fear, next.Anger);
            values[(observerId, subjectId)] = next;
            if (!previous.Equals(next)) Changed?.Invoke(observerId, subjectId, previous, next);
        }

        public RelationshipValues Apply(string observerId, string subjectId, SocialDelta delta)
        {
            var next = Get(observerId, subjectId).Plus(delta);
            Set(observerId, subjectId, next);
            return Get(observerId, subjectId);
        }

        public IReadOnlyCollection<string> RevealedFacts(string npcId) => Known(revealedFacts, npcId);
        public IReadOnlyCollection<string> ShownEvidence(string npcId) => Known(shownEvidence, npcId);
        public bool MarkRevealed(string npcId, string factId) => Known(revealedFacts, npcId).Add(factId);
        public bool MarkEvidenceShown(string npcId, string evidenceId) => Known(shownEvidence, npcId).Add(evidenceId);

        /// <summary>The NPC has seen proof that the player was on the layoff list too (a motive of their own).</summary>
        public bool KnowsPlayerSecret(string npcId) => knowsPlayerSecret.Contains(npcId);

        public bool MarkKnowsPlayerSecret(string npcId)
        {
            if (!IsNpc(npcId)) throw new KeyNotFoundException($"Unknown NPC '{npcId}'.");
            return knowsPlayerSecret.Add(npcId);
        }

        private HashSet<string> Known(Dictionary<string, HashSet<string>> table, string npcId) =>
            table.TryGetValue(npcId ?? string.Empty, out var set) ? set : throw new KeyNotFoundException($"Unknown NPC '{npcId}'.");

        private void Validate(string observerId, string subjectId)
        {
            if (!IsNpc(observerId)) throw new ArgumentException($"Observer '{observerId}' is not an NPC.");
            if (!IsActor(subjectId) || subjectId == observerId)
                throw new ArgumentException($"Subject '{subjectId}' must be the player or another NPC.");
        }
    }
}
