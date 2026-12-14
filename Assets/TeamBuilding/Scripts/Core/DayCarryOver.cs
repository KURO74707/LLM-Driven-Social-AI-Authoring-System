using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>One line on the end-of-day card, e.g. "Morgan noticed you cut them off."</summary>
    public sealed class CarryOverNote
    {
        public string NpcId { get; }
        public SocialValue Value { get; }
        public float Change { get; }
        public string Text { get; }

        public CarryOverNote(string npcId, SocialValue value, float change, string text)
        {
            NpcId = npcId;
            Value = value;
            Change = change;
            Text = text;
        }
    }

    /// <summary>
    /// Light carry-over from Day 0 into Day 1: how the player treated people before the death shifts where
    /// they start, but never by more than a cap, and never unlocks or locks a clue (facts only use Day 1 values).
    /// </summary>
    public static class DayCarryOver
    {
        /// <summary>Clamped change per value toward the player, from <paramref name="start"/> to <paramref name="end"/>.</summary>
        public static SocialDelta Change(RelationshipValues start, RelationshipValues end, float cap) => new SocialDelta(
            Clamp(end.Trust - start.Trust, cap), Clamp(end.Respect - start.Respect, cap),
            Clamp(end.Fear - start.Fear, cap), Clamp(end.Anger - start.Anger, cap));

        private static float Clamp(float value, float cap) => Math.Max(-cap, Math.Min(cap, value));

        /// <summary>
        /// Applies Day 0's capped changes to a fresh Day 1 graph. Only NPCs present in both are carried
        /// (Greg isn't in Day 1). Facts revealed and evidence shown are NOT carried.
        /// </summary>
        public static IReadOnlyDictionary<string, SocialDelta> Apply(IReadOnlyDictionary<string, RelationshipValues> dayStart,
            SocialGraph dayEnd, SocialGraph nextDay, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var applied = new Dictionary<string, SocialDelta>(StringComparer.Ordinal);
            foreach (var npc in nextDay.Npcs)
            {
                if (!dayEnd.IsNpc(npc.Id) || !dayStart.TryGetValue(npc.Id, out var start)) continue;
                var delta = Change(start, dayEnd.TowardPlayer(npc.Id), tuning.CarryOverCap);
                if (delta.IsZero) continue;
                nextDay.Apply(npc.Id, nextDay.PlayerId, delta);
                applied[npc.Id] = delta;
            }
            return applied;
        }

        /// <summary>Snapshot of every NPC's feelings toward the player, for <see cref="Apply"/>.</summary>
        public static IReadOnlyDictionary<string, RelationshipValues> Snapshot(SocialGraph graph) =>
            graph.Npcs.ToDictionary(n => n.Id, n => graph.TowardPlayer(n.Id), StringComparer.Ordinal);

        /// <summary>
        /// The biggest carried changes as end-of-day lines, using authored templates keyed like "respect_up"
        /// with {name} for the NPC. Changes smaller than the note threshold are ignored.
        /// </summary>
        public static IReadOnlyList<CarryOverNote> Notes(IReadOnlyDictionary<string, SocialDelta> applied, SocialGraph graph,
            IReadOnlyDictionary<string, string> templates, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var notes = new List<CarryOverNote>();
            foreach (var pair in applied)
                foreach (SocialValue value in Enum.GetValues(typeof(SocialValue)))
                {
                    float change = Get(pair.Value, value);
                    if (Math.Abs(change) < tuning.CarryOverNoteThreshold) continue;
                    string key = value.ToString().ToLowerInvariant() + (change > 0 ? "_up" : "_down");
                    if (templates == null || !templates.TryGetValue(key, out var template)) continue;
                    notes.Add(new CarryOverNote(pair.Key, value, change, template.Replace("{name}", graph.GetNpc(pair.Key).DisplayName)));
                }
            return notes.OrderByDescending(n => Math.Abs(n.Change)).Take(tuning.CarryOverMaxNotes).ToList();
        }

        private static float Get(SocialDelta d, SocialValue v) =>
            v == SocialValue.Trust ? d.Trust : v == SocialValue.Respect ? d.Respect : v == SocialValue.Fear ? d.Fear : d.Anger;

        /// <summary>Default note templates. Designers override them in the Day 0 asset.</summary>
        public static IReadOnlyDictionary<string, string> DefaultTemplates => new Dictionary<string, string>
        {
            ["trust_up"] = "{name} thinks you meant what you said.",
            ["trust_down"] = "{name} isn't sure you meant what you said.",
            ["respect_up"] = "{name} noticed you pulled your weight.",
            ["respect_down"] = "{name} noticed you leading from the back.",
            ["fear_up"] = "{name} flinches a little when you raise your voice.",
            ["fear_down"] = "{name} seems more relaxed around you.",
            ["anger_up"] = "{name} is still annoyed about earlier.",
            ["anger_down"] = "{name} has let go of earlier."
        };
    }
}
