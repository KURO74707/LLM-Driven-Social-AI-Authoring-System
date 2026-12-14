using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>How well the player hears someone speaking out loud.</summary>
    public enum Audibility
    {
        None,
        Muffled,
        Clear
    }

    /// <summary>An NPC as the player's camera sees it right now. Runtime fills it from the camera and raycasts.</summary>
    public readonly struct Listener
    {
        public readonly string NpcId;
        public readonly float ViewportX, ViewportY, Depth;
        public readonly float Distance;
        public readonly bool HasLineOfSight;

        public Listener(string npcId, float viewportX, float viewportY, float depth, float distance, bool hasLineOfSight)
        {
            NpcId = npcId;
            ViewportX = viewportX;
            ViewportY = viewportY;
            Depth = depth;
            Distance = distance;
            HasLineOfSight = hasLineOfSight;
        }
    }

    /// <summary>
    /// Rules for talking face to face through the bottom-left chat box. You speak to whoever you're looking at,
    /// you can only name listeners you can see, and you hear people clearly, muffled or not at all by distance.
    /// Texts (DMs, group chat) don't use any of this: see <see cref="ChatInbox"/>.
    /// </summary>
    public static class ProximityChat
    {
        public const string Ellipsis = "…";

        /// <summary>Clear within earshot, muffled a little further out, nothing beyond.</summary>
        public static Audibility Hears(float distance, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            if (distance < 0) return Audibility.None;
            if (Perception.CanHear(distance, tuning)) return Audibility.Clear;
            return distance <= tuning.MuffledRadius ? Audibility.Muffled : Audibility.None;
        }

        /// <summary>
        /// What a muffled line sounds like: every third word survives, the gaps become "…".
        /// Deterministic, so the same line always muffles the same way.
        /// </summary>
        public static string Muffle(string text)
        {
            var words = (text ?? string.Empty).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return Ellipsis;
            var parts = new List<string>();
            for (int i = 0; i < words.Length; i++)
            {
                if (i % 3 == 0) parts.Add(words[i].Trim('.', ',', '!', '?', ';', ':'));
                else if (parts.Count == 0 || parts[parts.Count - 1] != Ellipsis) parts.Add(Ellipsis);
            }
            if (parts[parts.Count - 1] != Ellipsis) parts.Add(Ellipsis);
            return string.Join(" ", parts);
        }

        /// <summary>Squared distance from the screen centre, in screen heights.</summary>
        public static float AimOffsetSquared(Listener l, float aspect)
        {
            float x = (l.ViewportX - 0.5f) * (aspect <= 0 ? 1 : aspect), y = l.ViewportY - 0.5f;
            return x * x + y * y;
        }

        /// <summary>
        /// People the player can see who would hear them clearly, nearest the screen centre first. The chat box may
        /// name these. Anyone in earshot but off screen still hears (and can gossip about it), but is never listed.
        /// </summary>
        public static IReadOnlyList<string> VisibleListeners(IEnumerable<Listener> listeners, float aspect, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            return (listeners ?? Enumerable.Empty<Listener>())
                .Where(l => Perception.CanHear(l.Distance, tuning) &&
                            Perception.PlayerWatches(l.ViewportX, l.ViewportY, l.Depth, l.Distance, l.HasLineOfSight, tuning))
                .OrderBy(l => AimOffsetSquared(l, aspect)).ThenBy(l => l.Distance)
                .Select(l => l.NpcId).Distinct().ToList();
        }

        /// <summary>
        /// Who a line is addressed to: the visible listener nearest the screen centre, if they're within
        /// <see cref="SocialTuning.AddressAimRadius"/> of it. Null means "everyone nearby".
        /// </summary>
        public static string Addressee(IEnumerable<Listener> listeners, float aspect, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var list = (listeners ?? Enumerable.Empty<Listener>()).ToList();
            float limit = tuning.AddressAimRadius * tuning.AddressAimRadius;
            var id = VisibleListeners(list, aspect, tuning).FirstOrDefault();
            if (id == null) return null;
            return AimOffsetSquared(list.First(l => l.NpcId == id), aspect) <= limit ? id : null;
        }

        /// <summary>Tab in the open chat box: everyone nearby, then each visible listener in turn, then back.</summary>
        public static string NextAddressee(IReadOnlyList<string> visible, string current)
        {
            if (visible == null || visible.Count == 0) return null;
            int i = current == null ? -1 : IndexOf(visible, current);
            return i + 1 < visible.Count ? visible[i + 1] : null;
        }

        private static int IndexOf(IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == id) return i;
            return -1;
        }
    }

    public enum ChatLineKind
    {
        /// <summary>The player said it out loud.</summary>
        Player,
        /// <summary>Someone said it and the player heard it clearly.</summary>
        Spoken,
        /// <summary>Someone said it a little out of earshot; the text is already muffled.</summary>
        Muffled,
        /// <summary>Italic stage direction ("Alex and Greg step away from the fire.").</summary>
        Narration,
        /// <summary>Feedback for the player ("No lines left today.").</summary>
        System
    }

    public sealed class ChatLine
    {
        public ChatLineKind Kind { get; }
        public string SpeakerId { get; }
        public string AddresseeId { get; }
        public string Text { get; }
        public float Time { get; }

        public ChatLine(ChatLineKind kind, string speakerId, string addresseeId, string text, float time)
        {
            Kind = kind;
            SpeakerId = speakerId;
            AddresseeId = addresseeId;
            Text = text ?? string.Empty;
            Time = time;
        }
    }

    /// <summary>
    /// The face-to-face transcript behind the chat box. Closed, the box shows the last few lines and lets each fade;
    /// open, it shows the whole history. Only lines the player actually heard go in.
    /// </summary>
    public sealed class ProximityChatLog
    {
        private readonly List<ChatLine> lines = new List<ChatLine>();
        private readonly SocialTuning tuning;

        public IReadOnlyList<ChatLine> Lines => lines;
        public event Action<ChatLine> Added;

        public ProximityChatLog(SocialTuning tuning = null) => this.tuning = tuning ?? new SocialTuning();

        public ChatLine Add(ChatLineKind kind, string speakerId, string addresseeId, string text, float now)
        {
            var line = new ChatLine(kind, speakerId, addresseeId, text, now);
            lines.Add(line);
            int extra = lines.Count - Math.Max(1, tuning.ChatHistoryLines);
            if (extra > 0) lines.RemoveRange(0, extra);
            Added?.Invoke(line);
            return line;
        }

        /// <summary>
        /// Adds a line someone spoke, as the player hears it from <paramref name="distance"/> metres. Returns null
        /// (and adds nothing) when it's out of earshot.
        /// </summary>
        public ChatLine Heard(string speakerId, string addresseeId, string text, float distance, float now)
        {
            switch (ProximityChat.Hears(distance, tuning))
            {
                case Audibility.Clear: return Add(ChatLineKind.Spoken, speakerId, addresseeId, text, now);
                case Audibility.Muffled: return Add(ChatLineKind.Muffled, speakerId, null, ProximityChat.Muffle(text), now);
                default: return null;
            }
        }

        /// <summary>1 while fresh, fading to 0 over <see cref="SocialTuning.ChatFadeSeconds"/>.</summary>
        public float Alpha(ChatLine line, float now)
        {
            float age = now - line.Time;
            if (age <= tuning.ChatLineSeconds) return 1;
            if (tuning.ChatFadeSeconds <= 0) return 0;
            return Math.Max(0, 1 - (age - tuning.ChatLineSeconds) / tuning.ChatFadeSeconds);
        }

        /// <summary>What the closed box shows: the newest lines that haven't faded, oldest first.</summary>
        public IReadOnlyList<ChatLine> Recent(float now) =>
            lines.Skip(Math.Max(0, lines.Count - Math.Max(0, tuning.ChatVisibleLines))).Where(l => Alpha(l, now) > 0).ToList();
    }
}
