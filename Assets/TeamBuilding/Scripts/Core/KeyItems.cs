using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>A one-off item found on the island. Not part of the quota; each changes what the player can do.</summary>
    public sealed class KeyItem
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        /// <summary>Where it's found (level design spot id).</summary>
        public string SpotId { get; }
        /// <summary>Set when the item is also evidence the player can show (the radio battery).</summary>
        public ClueInfo Evidence { get; }

        public KeyItem(string id, string displayName, string description, string spotId, ClueInfo evidence = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("An item needs an id.", nameof(id));
            Id = id;
            DisplayName = displayName ?? id;
            Description = description ?? string.Empty;
            SpotId = spotId;
            Evidence = evidence;
        }
    }

    /// <summary>The player's key items. Each can be used once; a used item is gone.</summary>
    public sealed class KeyItemBag
    {
        private readonly HashSet<string> held = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> Held => held;
        public bool Has(string itemId) => itemId != null && held.Contains(itemId);
        public bool WasUsed(string itemId) => itemId != null && used.Contains(itemId);

        /// <summary>False if already held or already used up.</summary>
        public bool Add(string itemId) => !string.IsNullOrWhiteSpace(itemId) && !used.Contains(itemId) && held.Add(itemId);

        /// <summary>Uses the item up. False if the player doesn't hold it.</summary>
        public bool TryUse(string itemId)
        {
            if (!Has(itemId)) return false;
            held.Remove(itemId);
            used.Add(itemId);
            return true;
        }
    }

    /// <summary>
    /// The island's key items (level design v2, Dec 20) and what using them does. Positions are in
    /// Documentation/TeamBuilding/level-design/island-greybox.md.
    /// </summary>
    public static class KeyItems
    {
        public const string FirstAidKit = "first_aid_kit";
        public const string FishingLine = "fishing_line";
        public const string FlareGun = "flare_gun";
        public const string RadioBattery = "radio_battery";

        public static IReadOnlyList<KeyItem> All() => new[]
        {
            new KeyItem(FirstAidKit, "First-aid kit", "A dented first-aid kit from the wrecked boat. One use.", "wrecked_boat"),
            new KeyItem(FishingLine, "Fishing line", "A spool of fishing line with hooks. Lets two people fish the lagoon.", "fishermans_hut"),
            new KeyItem(FlareGun, "Flare gun", "An orange flare gun with one cartridge.", "fishermans_hut"),
            new KeyItem(RadioBattery, "Radio battery", "The emergency radio's battery pack, hidden under the snacks.", "snack_stash",
                new ClueInfo("k_radio_battery", "Radio battery", "The battery pack missing from the emergency radio, found under the snacks in Alex's stash."))
        };

        public static KeyItem Get(string itemId) => All().FirstOrDefault(i => i.Id == itemId);

        /// <summary>
        /// Treating someone with the first-aid kit is a <see cref="SocialEventKind.Give"/> (the Director scores it for
        /// the target and every witness, like any gift). Uses the kit. Null if the player doesn't have it.
        /// </summary>
        public static SocialEvent UseFirstAidKit(KeyItemBag bag, int sequence, string playerId, string targetId, IEnumerable<string> witnesses) =>
            bag != null && bag.TryUse(FirstAidKit)
                ? new SocialEvent(sequence, SocialEventKind.Give, playerId, targetId, "the first-aid kit, and patches them up", witnesses)
                : null;

        /// <summary>
        /// Firing the flare. While the rescue ship is in sight (Day 3) it stops for the group even if the SOS sign isn't
        /// finished; at any other time the only cartridge is wasted. Either way it is used, and every NPC on the island
        /// sees it go up. Null if the player has no flare.
        /// </summary>
        public static bool? FireFlare(KeyItemBag bag, bool shipInSight) =>
            bag != null && bag.TryUse(FlareGun) ? shipInSight : (bool?)null;

        /// <summary>
        /// Putting the battery back in the camp radio calls for rescue (Day 3's ship comes early). Uses the battery.
        /// Every NPC gains Respect +RadioRescueRespect toward the player; the culprit, who hid it, gains Fear
        /// +RadioCulpritFear instead. False if the player doesn't hold the battery.
        /// </summary>
        public static bool InstallRadioBattery(KeyItemBag bag, SocialGraph graph, string culpritId, SocialTuning tuning)
        {
            if (bag == null || !bag.TryUse(RadioBattery)) return false;
            tuning = tuning ?? new SocialTuning();
            if (graph != null)
                foreach (var npc in graph.Npcs)
                    graph.Apply(npc.Id, graph.PlayerId, npc.Id == culpritId
                        ? new SocialDelta(0, 0, tuning.RadioCulpritFear, 0)
                        : new SocialDelta(0, tuning.RadioRescueRespect, 0, 0));
            return true;
        }
    }
}
