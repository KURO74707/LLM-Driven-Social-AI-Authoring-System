using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TeamBuilding.Social
{
    public enum PullAsideAnswer
    {
        /// <summary>Says no, out loud: "Whatever it is, say it here."</summary>
        Refuses,
        /// <summary>Comes along because they trust or respect the player.</summary>
        Willing,
        /// <summary>Comes along because they're afraid; fear lies still apply.</summary>
        Compelled
    }

    /// <summary>Whether an NPC agrees to step aside with the player (G).</summary>
    public static class PullAside
    {
        public static PullAsideAnswer Answer(RelationshipValues towardPlayer, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            if (towardPlayer.Trust >= tuning.PullAsideMinTrust || towardPlayer.Respect >= tuning.PullAsideMinRespect) return PullAsideAnswer.Willing;
            return towardPlayer.Fear >= tuning.PullAsideMinFear ? PullAsideAnswer.Compelled : PullAsideAnswer.Refuses;
        }
    }

    public enum PrivateChannel { InPerson, Dm }

    /// <summary>One private conversation: a pull-aside, or a day's DMs with one NPC.</summary>
    public sealed class PrivateTalk
    {
        private readonly List<string> playerLines = new List<string>();
        private readonly List<string> shownClueIds = new List<string>();
        private readonly HashSet<string> seenBy = new HashSet<string>(StringComparer.Ordinal);

        public int Id { get; }
        public string PartnerId { get; }
        public int Day { get; }
        public PrivateChannel Channel { get; }
        public IReadOnlyList<string> PlayerLines => playerLines;
        public IReadOnlyList<string> ShownClueIds => shownClueIds;
        public bool Ended { get; internal set; }
        /// <summary>Decided when the talk ends: the partner will pass it on at the next campfire.</summary>
        public bool WillLeak { get; internal set; }
        public bool Leaked { get; internal set; }

        internal PrivateTalk(int id, string partnerId, int day, PrivateChannel channel)
        {
            Id = id;
            PartnerId = partnerId;
            Day = day;
            Channel = channel;
        }

        public void AddPlayerLine(string text)
        {
            if (!string.IsNullOrWhiteSpace(text)) playerLines.Add(text.Trim());
        }

        public void AddShownClue(string clueId)
        {
            if (!string.IsNullOrWhiteSpace(clueId) && !shownClueIds.Contains(clueId)) shownClueIds.Add(clueId);
        }

        internal bool MarkSeenBy(string observerId) => seenBy.Add(observerId);
    }

    /// <summary>An observer who has now seen the player alone with the same partner too often.</summary>
    public sealed class SuspicionReport
    {
        public string ObserverId { get; }
        public string PartnerId { get; }
        public int Sightings { get; }

        public SuspicionReport(string observerId, string partnerId, int sightings)
        {
            ObserverId = observerId;
            PartnerId = partnerId;
            Sightings = sightings;
        }
    }

    /// <summary>A partner passing on what the player said in private.</summary>
    public sealed class LeakReport
    {
        public int TalkId { get; }
        public string TellerId { get; }
        public IReadOnlyList<string> ListenerIds { get; }
        /// <summary>True when the listener was named in the talk (double effect). Always false for screenshots.</summary>
        public bool ListenerNamed { get; }
        /// <summary>The player's most recent line from the talk, cut to the word limit.</summary>
        public string Quote { get; }
        public bool ToGroupChat { get; }
        public IReadOnlyList<string> SpreadClueIds { get; }

        public LeakReport(int talkId, string tellerId, IReadOnlyList<string> listenerIds, bool listenerNamed, string quote,
            bool toGroupChat, IReadOnlyList<string> spreadClueIds)
        {
            TalkId = talkId;
            TellerId = tellerId;
            ListenerIds = listenerIds;
            ListenerNamed = listenerNamed;
            Quote = quote ?? string.Empty;
            ToGroupChat = toGroupChat;
            SpreadClueIds = spreadClueIds;
        }
    }

    /// <summary>
    /// Private talks (pull aside, DMs): who saw the player alone with whom, the suspicion that builds, and leaks by
    /// partners who don't trust the player. One log for the whole run; it carries between days.
    /// </summary>
    public sealed class PrivateTalkLog
    {
        private readonly List<PrivateTalk> talks = new List<PrivateTalk>();
        private readonly Dictionary<(string observer, string partner), int> sightings = new Dictionary<(string, string), int>();

        public IReadOnlyList<PrivateTalk> Talks => talks;

        public PrivateTalk Begin(string partnerId, int day, PrivateChannel channel)
        {
            if (string.IsNullOrWhiteSpace(partnerId)) throw new ArgumentException("A private talk needs a partner.", nameof(partnerId));
            var talk = new PrivateTalk(talks.Count + 1, partnerId, day, channel);
            talks.Add(talk);
            return talk;
        }

        /// <summary>
        /// Ends the talk and decides whether the partner will leak it: Trust in the player below
        /// <see cref="SocialTuning.LeakMaxTrust"/>, or Anger at least <see cref="SocialTuning.LeakMinAnger"/>.
        /// A talk where the player said nothing and showed nothing has nothing to leak.
        /// </summary>
        public void End(PrivateTalk talk, SocialGraph graph, SocialTuning tuning)
        {
            if (talk == null || talk.Ended) return;
            tuning = tuning ?? new SocialTuning();
            talk.Ended = true;
            var v = graph.TowardPlayer(talk.PartnerId);
            bool hasContent = talk.PlayerLines.Count > 0 || talk.ShownClueIds.Count > 0;
            talk.WillLeak = hasContent && (v.Trust < tuning.LeakMaxTrust || v.Anger >= tuning.LeakMinAnger);
        }

        public int Sightings(string observerId, string partnerId) =>
            sightings.TryGetValue((observerId ?? string.Empty, partnerId ?? string.Empty), out var n) ? n : 0;

        /// <summary>
        /// NPCs who saw the player alone with the partner during an in-person talk (each counts once per talk). From
        /// <see cref="SocialTuning.PrivateSuspicionThreshold"/> sightings of the same pair on, each sighting applies:
        /// observer → player Trust −PrivateSuspicionTrust, Anger +PrivateSuspicionAnger; observer → partner
        /// Trust −PrivateSuspicionPartnerTrust.
        /// </summary>
        public IReadOnlyList<SuspicionReport> RecordSeen(PrivateTalk talk, IEnumerable<string> observerIds, SocialGraph graph, SocialTuning tuning)
        {
            var reports = new List<SuspicionReport>();
            if (talk == null || talk.Channel != PrivateChannel.InPerson) return reports;
            tuning = tuning ?? new SocialTuning();
            foreach (var observer in (observerIds ?? Enumerable.Empty<string>()).Distinct())
            {
                if (observer == talk.PartnerId || !graph.IsNpc(observer) || !talk.MarkSeenBy(observer)) continue;
                int n = Sightings(observer, talk.PartnerId) + 1;
                sightings[(observer, talk.PartnerId)] = n;
                if (n < tuning.PrivateSuspicionThreshold) continue;
                graph.Apply(observer, graph.PlayerId, new SocialDelta(-tuning.PrivateSuspicionTrust, 0, 0, tuning.PrivateSuspicionAnger));
                graph.Apply(observer, talk.PartnerId, new SocialDelta(-tuning.PrivateSuspicionPartnerTrust, 0, 0, 0));
                reports.Add(new SuspicionReport(observer, talk.PartnerId, n));
            }
            return reports;
        }

        /// <summary>
        /// Campfire: every ended talk that will leak and whose partner is present is passed on once. The listener is an
        /// NPC the player named in the talk (if present), else the present NPC the partner trusts most. The listener
        /// loses <see cref="SocialTuning.LeakTrust"/> toward the player (doubled if named), and every clue shown in the
        /// talk counts as shown to them (Greg's phone also reveals the player's secret).
        /// </summary>
        public IReadOnlyList<LeakReport> SpreadLeaks(SocialGraph graph, IEnumerable<string> presentNpcIds, IEnumerable<ClueInfo> clueCatalog, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var present = (presentNpcIds ?? Enumerable.Empty<string>()).Where(graph.IsNpc).Distinct().ToList();
            var reports = new List<LeakReport>();
            foreach (var talk in talks.Where(t => t.Ended && t.WillLeak && !t.Leaked && present.Contains(t.PartnerId)))
            {
                var others = present.Where(id => id != talk.PartnerId).ToList();
                if (others.Count == 0) continue;
                var named = others.Where(id => Names(graph, talk, id)).ToList();
                string listener = (named.Count > 0 ? named : others)
                    .OrderByDescending(id => graph.Get(talk.PartnerId, id).Trust).ThenBy(id => id, StringComparer.Ordinal).First();
                bool isNamed = named.Contains(listener);
                graph.Apply(listener, graph.PlayerId, new SocialDelta(-tuning.LeakTrust * (isNamed ? 2 : 1), 0, 0, 0));
                var spread = Spread(graph, talk, new[] { listener }, clueCatalog);
                talk.Leaked = true;
                reports.Add(new LeakReport(talk.Id, talk.PartnerId, new[] { listener }, isNamed, Quote(talk, tuning), false, spread));
            }
            return reports;
        }

        /// <summary>
        /// The screenshot: a DM partner whose Anger is at least <see cref="SocialTuning.LeakToGroupMinAnger"/> posts the
        /// player's DM to the group chat, right away. Every other NPC is a listener (single LeakTrust, clues spread).
        /// Null if the talk isn't a DM, has nothing in it, already leaked, or the partner isn't angry enough.
        /// </summary>
        public LeakReport Screenshot(PrivateTalk dm, SocialGraph graph, IEnumerable<ClueInfo> clueCatalog, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            if (dm == null || dm.Channel != PrivateChannel.Dm || dm.Leaked || dm.PlayerLines.Count == 0) return null;
            if (graph.TowardPlayer(dm.PartnerId).Anger < tuning.LeakToGroupMinAnger) return null;
            var listeners = graph.Npcs.Select(n => n.Id).Where(id => id != dm.PartnerId).ToList();
            foreach (var id in listeners) graph.Apply(id, graph.PlayerId, new SocialDelta(-tuning.LeakTrust, 0, 0, 0));
            var spread = Spread(graph, dm, listeners, clueCatalog);
            dm.Leaked = true;
            return new LeakReport(dm.Id, dm.PartnerId, listeners, false, Quote(dm, tuning), true, spread);
        }

        /// <summary>Whether any of the player's lines in the talk names the NPC (display name or id, whole word, any case).</summary>
        public static bool Names(SocialGraph graph, PrivateTalk talk, string npcId)
        {
            if (!graph.TryGetNpc(npcId, out var npc)) return false;
            var pattern = new Regex(@"\b(" + Regex.Escape(npc.DisplayName) + "|" + Regex.Escape(npc.Id) + @")\b", RegexOptions.IgnoreCase);
            return talk.PlayerLines.Any(l => pattern.IsMatch(l));
        }

        private static IReadOnlyList<string> Spread(SocialGraph graph, PrivateTalk talk, IEnumerable<string> listeners, IEnumerable<ClueInfo> clueCatalog)
        {
            var catalog = (clueCatalog ?? Evidence.All()).ToDictionary(c => c.Id, StringComparer.Ordinal);
            foreach (var listener in listeners)
                foreach (var clueId in talk.ShownClueIds)
                {
                    graph.MarkEvidenceShown(listener, clueId);
                    if (catalog.TryGetValue(clueId, out var clue) && clue.RevealsPlayerSecret) graph.MarkKnowsPlayerSecret(listener);
                }
            return talk.ShownClueIds.ToList();
        }

        private static string Quote(PrivateTalk talk, SocialTuning tuning)
        {
            var last = talk.PlayerLines.LastOrDefault();
            if (last == null) return string.Empty;
            var words = last.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length <= tuning.MaxWordsPerLine ? last : string.Join(" ", words.Take(tuning.MaxWordsPerLine)) + "…";
        }
    }
}
