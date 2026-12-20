using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>One line of an authored NPC-to-NPC conversation.</summary>
    public sealed class ConversationLine
    {
        public string SpeakerId { get; }
        public string Text { get; }
        /// <summary>What they say instead when they notice the player. Null = they go quiet.</summary>
        public string CoverText { get; }
        /// <summary>Optional fact the speaker reveals with this line (must be one of the speaker's facts).</summary>
        public string FactId { get; }

        public ConversationLine(string speakerId, string text, string coverText = null, string factId = null)
        {
            if (string.IsNullOrWhiteSpace(speakerId)) throw new ArgumentException("A line needs a speaker.", nameof(speakerId));
            SpeakerId = speakerId;
            Text = text ?? string.Empty;
            CoverText = string.IsNullOrWhiteSpace(coverText) ? null : coverText;
            FactId = string.IsNullOrWhiteSpace(factId) ? null : factId;
        }
    }

    /// <summary>
    /// A short authored conversation between NPCs at a spot, played whether or not the player is there.
    /// The truth stays authored; the player overhears it, catches fragments, or misses it.
    /// </summary>
    public sealed class NpcConversation
    {
        public string Id { get; }
        public int Day { get; }
        public IReadOnlyList<string> SpeakerIds { get; }
        public string SpotId { get; }
        /// <summary>Milestone that starts the delay (like StoryBeat.AfterStep); null = start of the day.</summary>
        public string AfterMilestone { get; }
        public float DelaySeconds { get; }
        public IReadOnlyList<ConversationLine> Lines { get; }
        /// <summary>For the receipt: "Morgan and Priya arguing at the spring".</summary>
        public string Summary { get; }

        public NpcConversation(string id, int day, IEnumerable<string> speakerIds, string spotId, string afterMilestone,
            float delaySeconds, IEnumerable<ConversationLine> lines, string summary)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A conversation needs an id.", nameof(id));
            Id = id;
            Day = day;
            SpeakerIds = (speakerIds ?? Enumerable.Empty<string>()).Distinct().ToList().AsReadOnly();
            SpotId = spotId;
            AfterMilestone = string.IsNullOrWhiteSpace(afterMilestone) ? null : afterMilestone;
            DelaySeconds = Math.Max(0, delaySeconds);
            Lines = (lines ?? Enumerable.Empty<ConversationLine>()).ToList().AsReadOnly();
            Summary = summary ?? id;
            if (Lines.Any(l => !SpeakerIds.Contains(l.SpeakerId)))
                throw new ArgumentException($"Every line in '{id}' must be spoken by one of its speakers.", nameof(lines));
        }
    }

    /// <summary>Whether NPCs say what they mean when the player might be listening.</summary>
    public static class Candor
    {
        /// <summary>
        /// Whether a talking NPC sees the player: line of sight, within sight range, and inside their view cone
        /// (<see cref="SocialTuning.NpcViewAngle"/>, centred on where they face). <paramref name="angleFromFacing"/> is
        /// the angle in degrees between the NPC's facing and the direction to the player. Pass the result to
        /// <see cref="SpeaksFreely"/>. A player behind them can sneak close.
        /// </summary>
        public static bool SeesPlayer(float angleFromFacing, float distance, bool hasLineOfSight, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            return Perception.CanSee(distance, hasLineOfSight, tuning) && Math.Abs(angleFromFacing) <= tuning.NpcViewAngle / 2f;
        }

        /// <summary>
        /// A speaker who can see the player within <see cref="SocialTuning.CandorNoticeRadius"/> switches to their cover
        /// line, unless their Trust in the player is at least <see cref="SocialTuning.CandorMinTrust"/>.
        /// <paramref name="seesPlayer"/> is the NPC's own sight (line of sight from their eyes), not the camera's.
        /// </summary>
        public static bool SpeaksFreely(SocialGraph graph, string speakerId, bool seesPlayer, float distanceToPlayer, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            bool noticed = seesPlayer && distanceToPlayer >= 0 && distanceToPlayer <= tuning.CandorNoticeRadius;
            return !noticed || (graph != null && graph.TowardPlayer(speakerId).Trust >= tuning.CandorMinTrust);
        }
    }

    public enum OverheardOutcome
    {
        /// <summary>The player heard nothing.</summary>
        Missed,
        /// <summary>They noticed the player and switched to cover lines at least once.</summary>
        Covered,
        /// <summary>Some lines heard, but under half of them clearly.</summary>
        Partial,
        /// <summary>At least half the lines heard clearly, none covered.</summary>
        Heard
    }

    /// <summary>What the player caught of each NPC conversation, for fact unlocks and the ending receipt.</summary>
    public sealed class OverheardLog
    {
        private readonly Dictionary<string, NpcConversation> conversations = new Dictionary<string, NpcConversation>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<int, (Audibility heard, bool covered)>> lines =
            new Dictionary<string, Dictionary<int, (Audibility, bool)>>(StringComparer.Ordinal);

        /// <summary>Registers a conversation (call when the day loads), so a talk the player never came near still counts as missed.</summary>
        public void Schedule(NpcConversation conversation)
        {
            if (conversation == null) return;
            conversations[conversation.Id] = conversation;
            if (!lines.ContainsKey(conversation.Id)) lines[conversation.Id] = new Dictionary<int, (Audibility, bool)>();
        }

        /// <summary>
        /// Records how the player heard one line. A line with a fact, heard clearly and not covered, counts as the
        /// speaker revealing it (marked in the graph); the reveal is returned for the ledger. Otherwise null.
        /// </summary>
        public FactReveal Record(NpcConversation conversation, int lineIndex, Audibility heard, bool covered, SocialGraph graph)
        {
            if (conversation == null || lineIndex < 0 || lineIndex >= conversation.Lines.Count) return null;
            Schedule(conversation);
            var log = lines[conversation.Id];
            log.TryGetValue(lineIndex, out var prior);
            log[lineIndex] = (heard > prior.heard ? heard : prior.heard, covered || prior.covered);

            var line = conversation.Lines[lineIndex];
            if (line.FactId == null || covered || heard != Audibility.Clear || graph == null) return null;
            if (!graph.TryGetNpc(line.SpeakerId, out var npc)) return null;
            var fact = npc.Facts.FirstOrDefault(f => f.Id == line.FactId);
            if (fact == null) return null;
            graph.MarkRevealed(line.SpeakerId, fact.Id);
            return new FactReveal(fact, RevealKind.Truthful, line.Text);
        }

        public OverheardOutcome Outcome(string conversationId)
        {
            if (!conversations.TryGetValue(conversationId ?? string.Empty, out var c)) return OverheardOutcome.Missed;
            var log = lines[c.Id];
            if (log.Values.Any(l => l.covered)) return OverheardOutcome.Covered;
            int clear = log.Values.Count(l => l.heard == Audibility.Clear);
            if (c.Lines.Count > 0 && clear * 2 >= c.Lines.Count) return OverheardOutcome.Heard;
            return log.Values.Any(l => l.heard != Audibility.None) ? OverheardOutcome.Partial : OverheardOutcome.Missed;
        }

        /// <summary>Conversations of that day the player missed entirely, for the receipt.</summary>
        public IReadOnlyList<NpcConversation> Missed(int day) =>
            conversations.Values.Where(c => c.Day == day && Outcome(c.Id) == OverheardOutcome.Missed).ToList();
    }
}
