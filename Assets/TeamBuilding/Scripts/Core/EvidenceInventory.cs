using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>Authored clue data the player can see. Never contains the hidden truth.</summary>
    public sealed class ClueInfo
    {
        public string Id { get; }
        public string DisplayName { get; }
        /// <summary>What the player (and anyone shown it) can see, e.g. "A safety rope, cut cleanly halfway through."</summary>
        public string Description { get; }
        /// <summary>Showing it reveals the player was on the layoff list too (Greg's phone).</summary>
        public bool RevealsPlayerSecret { get; }

        public ClueInfo(string id, string displayName, string description, bool revealsPlayerSecret = false)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A clue needs an id.", nameof(id));
            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            Description = description ?? string.Empty;
            RevealsPlayerSecret = revealsPlayerSecret;
        }
    }

    /// <summary>The player's collected clues, in pickup order.</summary>
    public sealed class EvidenceInventory
    {
        private readonly List<ClueInfo> clues = new List<ClueInfo>();
        public IReadOnlyList<ClueInfo> Clues => clues;
        public event Action<ClueInfo> Added;

        public bool Has(string clueId) => clues.Any(c => c.Id == clueId);

        public bool Add(ClueInfo clue)
        {
            if (clue == null || Has(clue.Id)) return false;
            clues.Add(clue);
            Added?.Invoke(clue);
            return true;
        }

        public ClueInfo Get(string clueId) => clues.FirstOrDefault(c => c.Id == clueId);
    }
}
