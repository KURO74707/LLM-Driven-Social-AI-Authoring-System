using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>
    /// A debug starting point ("start Day 2 with the rope and phone, Morgan furious") so a playtest never has to
    /// replay earlier days. Applied on top of a fresh graph built from the cast assets.
    /// </summary>
    public sealed class DayPreset
    {
        public string Id { get; }
        public string Label { get; }
        public int Day { get; }
        public IReadOnlyList<string> ClueIds { get; }
        /// <summary>Feelings toward the player to set; NPCs not listed keep their asset start values.</summary>
        public IReadOnlyDictionary<string, RelationshipValues> TowardPlayer { get; }
        /// <summary>Facts each NPC has already said (npc id -> fact ids).</summary>
        public IReadOnlyDictionary<string, string[]> RevealedFacts { get; }
        /// <summary>Clues each NPC has already been shown (npc id -> clue ids). Showing C2 also marks the player's secret.</summary>
        public IReadOnlyDictionary<string, string[]> ShownEvidence { get; }

        public DayPreset(string id, string label, int day, IEnumerable<string> clueIds,
            IReadOnlyDictionary<string, RelationshipValues> towardPlayer = null,
            IReadOnlyDictionary<string, string[]> revealedFacts = null,
            IReadOnlyDictionary<string, string[]> shownEvidence = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A preset needs an id.", nameof(id));
            Id = id;
            Label = label ?? id;
            Day = day;
            ClueIds = (clueIds ?? Enumerable.Empty<string>()).ToList();
            TowardPlayer = towardPlayer ?? new Dictionary<string, RelationshipValues>();
            RevealedFacts = revealedFacts ?? new Dictionary<string, string[]>();
            ShownEvidence = shownEvidence ?? new Dictionary<string, string[]>();
        }

        public void Apply(SocialGraph graph, EvidenceInventory inventory, IEnumerable<ClueInfo> clueCatalog)
        {
            var catalog = (clueCatalog ?? Evidence.All()).ToDictionary(c => c.Id, StringComparer.Ordinal);
            foreach (var id in ClueIds)
                if (catalog.TryGetValue(id, out var clue)) inventory?.Add(clue);
            foreach (var pair in TowardPlayer)
                if (graph.IsNpc(pair.Key)) graph.Set(pair.Key, graph.PlayerId, pair.Value);
            foreach (var pair in RevealedFacts)
                if (graph.IsNpc(pair.Key)) foreach (var fact in pair.Value) graph.MarkRevealed(pair.Key, fact);
            foreach (var pair in ShownEvidence)
            {
                if (!graph.IsNpc(pair.Key)) continue;
                foreach (var clueId in pair.Value)
                {
                    graph.MarkEvidenceShown(pair.Key, clueId);
                    if (catalog.TryGetValue(clueId, out var clue) && clue.RevealsPlayerSecret) graph.MarkKnowsPlayerSecret(pair.Key);
                }
            }
        }
    }

    /// <summary>
    /// Day 2 (SOS sign) and the evening campfires, from the design doc. In code for tests and the asset
    /// generator; designers tune the generated assets, not this file. Scripted beats use milestone ids
    /// (see <see cref="Milestones"/>) as their AfterStep.
    /// </summary>
    public static class DayTwoContent
    {
        public const string SignJobId = "day2_sos_sign";
        public const int SignTrips = 3;
        public const int BodiesPerTrip = 2;
        public const float SecondsPerTrip = 35f;

        /// <summary>Milestones the Unity side reports to <see cref="BeatScheduler.StepCompleted"/>.</summary>
        public static class Milestones
        {
            public const string JobStarted = "job_started";
            public const string FirstTrip = "trip_1";
            public const string JobDone = "job_done";
            public const string SatAtFire = "sat_at_fire";
        }

        /// <summary>Agenda fit for the SOS job: Sam wants rescue; Alex doesn't want anyone near the log pile (his stash).</summary>
        public static int AgendaFit(string npcId) => npcId == "sam" ? 1 : npcId == "alex" ? -1 : 0;

        /// <summary>Searchable spots: who owns them, the clue inside, and what the act looks like to a witness.</summary>
        public static IReadOnlyList<SearchSpot> SearchSpots() => new[]
        {
            new SearchSpot("snack_stash", "alex", Evidence.Multitool, "snack stash", available: DayPhase.Day),
            new SearchSpot("priya_bag", "priya", Evidence.IncidentReport, "bag", available: DayPhase.Evening)
        };

        public static IReadOnlyList<StoryBeat> MorningBeats() => new[]
        {
            new StoryBeat("d2_morning", null, 1, null, BeatChannel.Notification, "Good morning, team! 🌅 Day 2 of Team Offsite 2026. Today's theme: Resilience!"),
            new StoryBeat("d2_sam_accuses", null, 4, "sam", BeatChannel.GroupChat, "i saw morgan's hand. right before greg fell. sorry but someone had to say it"),
            new StoryBeat("d2_morgan_snaps", null, 9, "morgan", BeatChannel.GroupChat, "Delete that, Sam. Right now."),
            new StoryBeat("d2_priya_calm", null, 14, "priya", BeatChannel.GroupChat, "Let's keep speculation off the team channel, please. 🙏"),
            new StoryBeat("d2_plane", null, 20, null, BeatChannel.Stage, "A plane drones past, high and far. Nobody on board looks down. You need a sign they can see.", "plane_flyover"),
            new StoryBeat("d2_brief", null, 26, "morgan", BeatChannel.Say, "We need an SOS on the beach. Logs from the forest. Two to a log."),
            new StoryBeat("d2_alex_hovers", Milestones.FirstTrip, 5, null, BeatChannel.Stage, "Alex lingers by the log pile instead of coming back with the others.", "alex_guards_pile"),
            new StoryBeat("d2_priya_report", Milestones.JobDone, 4, "priya", BeatChannel.GroupChat, "Good work today, all. I've drafted the incident report, just routine. Dinner at the fire. 🔥")
        };

        public static IReadOnlyList<NotificationTime> DayNotifications() => new[]
        {
            new NotificationTime(60, "Reminder: Restructuring FAQs are now available in the HR hub. 📄"),
            new NotificationTime(170, "Snack inventory low. Please expense responsibly! 🍫"),
            new NotificationTime(280, "Your manager hasn't checked in today. Need support? Contact HR."),
            new NotificationTime(360, "🌅 Sunset in 1 minute. Golden hour = great team photos!")
        };

        /// <summary>What someone says as the player sits down at the fire, per evening (day number).</summary>
        public static StoryBeat CampfireOpener(int day) => day == 1
            ? new StoryBeat("d1_fire_open", Milestones.SatAtFire, 2, "priya", BeatChannel.Say, "I think we should agree it was an accident. For Greg's family.")
            : new StoryBeat("d2_fire_open", Milestones.SatAtFire, 2, "morgan", BeatChannel.Say, "So. Are we going to talk about what Sam posted, or not?");

        /// <summary>Debug presets for "start at Day 2" (F2 menu). Day 3 presets live with the Day 3 content.</summary>
        public static IReadOnlyList<DayPreset> Presets() => new[]
        {
            new DayPreset("day2_typical", "Day 2: rope + phone, nobody shown", 2, new[] { Evidence.CutRope, Evidence.GregsPhone }),
            new DayPreset("day2_respected", "Day 2: respected lead, phone shown to Alex", 2, new[] { Evidence.CutRope, Evidence.GregsPhone },
                new Dictionary<string, RelationshipValues>
                {
                    ["morgan"] = new RelationshipValues(45, 62, 5, 30),
                    ["sam"] = new RelationshipValues(66, 60, 10, 5),
                    ["alex"] = new RelationshipValues(62, 55, 5, 20),
                    ["priya"] = new RelationshipValues(58, 60, 5, 10)
                },
                shownEvidence: new Dictionary<string, string[]> { ["alex"] = new[] { Evidence.GregsPhone } }),
            new DayPreset("day2_feared", "Day 2: feared lead, Morgan furious", 2, new[] { Evidence.CutRope },
                new Dictionary<string, RelationshipValues>
                {
                    ["morgan"] = new RelationshipValues(25, 35, 30, 80),
                    ["sam"] = new RelationshipValues(40, 30, 70, 20),
                    ["alex"] = new RelationshipValues(35, 30, 60, 35),
                    ["priya"] = new RelationshipValues(30, 35, 55, 30)
                })
        };
    }

    public enum DayPhase { Day, Evening }

    /// <summary>A place the player can search (hold E) for a clue. Searching someone's things is a social act.</summary>
    public sealed class SearchSpot
    {
        public string Id { get; }
        public string OwnerId { get; }
        public string ClueId { get; }
        /// <summary>Used in the Search event's content: "[searches alex's snack stash]".</summary>
        public string Noun { get; }
        public DayPhase Available { get; }

        public SearchSpot(string id, string ownerId, string clueId, string noun, DayPhase available)
        {
            Id = id;
            OwnerId = ownerId;
            ClueId = clueId;
            Noun = noun;
            Available = available;
        }

        /// <summary>The event to submit when a search finishes. Witnesses come from PerceptionService (sight, like any physical act).</summary>
        public SocialEvent ToEvent(int sequence, string playerId, IEnumerable<string> witnesses) =>
            new SocialEvent(sequence, SocialEventKind.Search, playerId, OwnerId, Noun, witnesses);

        /// <summary>True when the owner saw it: the owner then reacts (Director-scored; ActionPolicy may allow avoid or, at high anger, attack).</summary>
        public bool CaughtBy(IEnumerable<string> witnesses) => witnesses != null && witnesses.Contains(OwnerId);
    }

    /// <summary>A scripted app notification at a time into the day.</summary>
    public sealed class NotificationTime
    {
        public float Seconds { get; }
        public string Text { get; }
        public NotificationTime(float seconds, string text)
        {
            Seconds = seconds;
            Text = text;
        }
    }
}
