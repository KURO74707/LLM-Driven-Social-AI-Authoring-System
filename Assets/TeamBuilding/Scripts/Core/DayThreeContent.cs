using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>A Day 3 debug start (F2): a normal DayPreset plus what Day 2 left behind.</summary>
    public sealed class DayThreePreset
    {
        public DayPreset Preset { get; }
        public bool SignFinished { get; }
        public bool RadioCalled { get; }
        /// <summary>If set, every other NPC's Respect toward the rival (Morgan) is set to this (to test Hostile takeover).</summary>
        public float? RivalRespect { get; }
        /// <summary>The ending this preset should reach when the player accuses Alex (checked by tests).</summary>
        public Ending ExpectedWhenAccusingCulprit { get; }

        public DayThreePreset(DayPreset preset, bool signFinished, bool radioCalled, Ending expected, float? rivalRespect = null)
        {
            Preset = preset ?? throw new ArgumentNullException(nameof(preset));
            SignFinished = signFinished;
            RadioCalled = radioCalled;
            ExpectedWhenAccusingCulprit = expected;
            RivalRespect = rivalRespect;
        }

        public void Apply(SocialGraph graph, EvidenceInventory inventory, IEnumerable<ClueInfo> clueCatalog)
        {
            Preset.Apply(graph, inventory, clueCatalog);
            if (RivalRespect == null) return;
            foreach (var npc in graph.Npcs.Where(n => n.Id != DayThreeContent.RivalId))
            {
                var v = graph.Get(npc.Id, DayThreeContent.RivalId);
                graph.Set(npc.Id, DayThreeContent.RivalId, new RelationshipValues(v.Trust, RivalRespect.Value, v.Fear, v.Anger));
            }
        }
    }

    /// <summary>
    /// Day 3 (the ship, the boat, the accusation, the vote and the endings), from the design doc. In code for tests and
    /// the asset generator; designers tune the generated assets. Phone moments and NPC talks for Day 3 are in
    /// <see cref="IslandTalkContent"/> (day 3).
    /// </summary>
    public static class DayThreeContent
    {
        public const string CulpritId = "alex";
        public const string RivalId = "morgan";
        public const string BoatJobId = "day3_push_boat";
        /// <summary>Below this Trust, an NPC who knows the player's secret suspects the player.</summary>
        public const float SecretSuspicionMaxTrust = 40f;

        public static class Milestones
        {
            public const string ShipSighted = "ship_sighted";
            public const string ShipStopped = "ship_stopped";
            public const string BoatLaunched = "boat_launched";
            public const string Accused = "accused";
        }

        /// <summary>
        /// Who an NPC would leave behind on their own (Emily, Dec 14): Sam → Morgan; Morgan → the player if he knows
        /// their secret, else Sam; Priya → nobody ("accident"); Alex → Morgan. Overrides, in order: anyone but Alex who
        /// has been shown the multitool (C3) or Sam's photo (C5) suspects Alex; anyone who knows the player's secret
        /// (they were on the layoff list too) and trusts them less than <see cref="SecretSuspicionMaxTrust"/> suspects
        /// the player. That is how a leak or a careless reveal of Greg's phone can get the player voted off.
        /// </summary>
        public static string OwnSuspicion(SocialGraph graph, string npcId)
        {
            if (npcId != CulpritId)
            {
                var shown = graph.ShownEvidence(npcId);
                if (shown.Contains(Evidence.Multitool) || shown.Contains(Evidence.SamsPhoto)) return CulpritId;
            }
            if (graph.KnowsPlayerSecret(npcId) && graph.TowardPlayer(npcId).Trust < SecretSuspicionMaxTrust) return graph.PlayerId;
            switch (npcId)
            {
                case "sam": return "morgan";
                case "morgan": return graph.KnowsPlayerSecret("morgan") ? graph.PlayerId : "sam";
                case "alex": return "morgan";
                default: return null; // Priya (and Jordan): "it was an accident"
            }
        }

        public static IReadOnlyList<StoryBeat> MorningBeats() => new[]
        {
            new StoryBeat("d3_morning", null, 1, null, BeatChannel.Notification, "Final day of Team Offsite 2026! Checkout is at noon. 🧳"),
            new StoryBeat("d3_priya_statement", null, 8, "priya", BeatChannel.GroupChat, "Let's agree on one statement before pickup. I'll draft it. 🙏"),
            new StoryBeat("d3_morgan_reply", null, 13, "morgan", BeatChannel.GroupChat, "Priya's drafting our memories now."),
            new StoryBeat("d3_ship", Milestones.ShipSighted, 0, null, BeatChannel.Stage, "A ship on the horizon. The wrecked boat at the dock fits four. There are five of you.", "ship_appears"),
            new StoryBeat("d3_capacity", Milestones.ShipSighted, 4, null, BeatChannel.Notification, "📣 Reminder: leave no colleague behind! (Capacity limits may apply.)"),
            new StoryBeat("d3_morgan_boat", Milestones.ShipStopped, 2, "morgan", BeatChannel.Say, "Boat's in the water first. Then we decide who waits."),
            new StoryBeat("d3_accusation", Milestones.BoatLaunched, 3, null, BeatChannel.Stage, "Four seats. Everyone looks at you. You're the lead.", "start_accusation")
        };

        /// <summary>What the accused says when the player names them (out loud, at the boat).</summary>
        public static string AccusedLine(string npcId)
        {
            switch (npcId)
            {
                case "morgan": return "Of course. Blame the guy who tried to catch him.";
                case "sam": return "please. i have a reference letter pending.";
                case "alex": return "Me? I can't even open a coconut.";
                case "priya": return "I'll need that accusation in writing.";
                default: return "You're making a mistake.";
            }
        }

        /// <summary>What an NPC says as they vote. [Target] is the name they vote for.</summary>
        public static string VoteLine(string npcId, VoteReason reason)
        {
            switch (reason)
            {
                case VoteReason.FollowsRespect:
                    return npcId == "morgan" ? "I hate this. But you're right." : npcId == "sam" ? "ok. i trust you." : npcId == "alex" ? "...Fine. Boss's call." : "I'll support the team lead's decision.";
                case VoteReason.FollowsFear:
                    return npcId == "morgan" ? "Fine. Your way. For now." : npcId == "sam" ? "whatever you say. please don't look at me like that." : npcId == "alex" ? "Sure, sure. Whatever you want." : "Noted. Under protest.";
                case VoteReason.OwnSuspicion:
                    return npcId == "morgan" ? "[Target]. Obviously." : npcId == "sam" ? "it's [Target]. i know what i saw." : npcId == "alex" ? "[Target]. We all saw the hand." : "[Target], if I must.";
                default:
                    return npcId == "priya" ? "It was an accident. I'm not naming anyone." : "I'm not naming anyone.";
            }
        }

        public static string EndingTitle(Ending ending)
        {
            switch (ending)
            {
                case Ending.Promoted: return "Promoted";
                case Ending.RightCallWrongWay: return "Right call, wrong way";
                case Ending.WrongPerson: return "Wrong person";
                case Ending.VotedOff: return "Voted off the island";
                case Ending.Mutiny: return "Mutiny";
                default: return "Hostile takeover";
            }
        }

        /// <summary>The ending card's text. [Stays] is the name of whoever stays behind.</summary>
        public static string EndingText(Ending ending)
        {
            switch (ending)
            {
                case Ending.Promoted: return "Alex stays behind. On the boat they make room for you, and back at the office they vouch for you. The app pings: \"Congrats on your new role! 🎉\"";
                case Ending.RightCallWrongWay: return "Alex stays behind. On the boat nobody speaks to you. Priya logs a concern about your leadership style.";
                case Ending.WrongPerson: return "[Stays] stays behind. Alex sits next to you on the way home and offers you a snack.";
                case Ending.VotedOff: return "The vote is clear, and it's you. Four seats, four coworkers. The app pings: \"Your access has been updated.\"";
                case Ending.Mutiny: return "Nobody waits for a vote. They push off without you. The app pings: \"Team Offsite 2026: complete ✅\"";
                default: return "Morgan steps up. \"I'll decide.\" The group agrees, and Morgan decides it's you.";
            }
        }

        /// <summary>The receipt's first section: what really happened. Shown in every ending.</summary>
        public const string WhatReallyHappened =
            "Alex cut the safety rope halfway the night before, with his multitool. He wanted Greg in hospital, not dead: Greg had booked a private audit of Alex's expenses. " +
            "Priya pulled Morgan aside five minutes before the fall to warn him about the layoffs, so Morgan was late to catch. " +
            "Sam's photo caught Morgan reaching, too late, with Alex by the anchor tree. Alex hid the radio battery so nobody could call for help before he'd dumped the evidence.";

        /// <summary>Debug starts for Day 3 (F2), each reaching a known ending when the player accuses Alex.</summary>
        public static IReadOnlyList<DayThreePreset> Presets()
        {
            var allClues = new[] { Evidence.CutRope, Evidence.GregsPhone, Evidence.Multitool, Evidence.IncidentReport };
            RelationshipValues V(float t, float r, float f, float a) => new RelationshipValues(t, r, f, a);
            Dictionary<string, RelationshipValues> All(RelationshipValues v) =>
                new Dictionary<string, RelationshipValues> { ["morgan"] = v, ["sam"] = v, ["alex"] = v, ["priya"] = v };

            return new[]
            {
                new DayThreePreset(new DayPreset("day3_respected", "Day 3: respected lead, all clues", 3, allClues, All(V(60, 70, 10, 15)),
                    shownEvidence: new Dictionary<string, string[]> { ["sam"] = new[] { Evidence.Multitool } }),
                    signFinished: true, radioCalled: false, Ending.Promoted, rivalRespect: 40),
                new DayThreePreset(new DayPreset("day3_feared", "Day 3: feared lead, all clues", 3, allClues, All(V(30, 30, 70, 40))),
                    signFinished: true, radioCalled: false, Ending.RightCallWrongWay, rivalRespect: 20),
                new DayThreePreset(new DayPreset("day3_exposed", "Day 3: low trust, everyone saw Greg's phone", 3,
                    new[] { Evidence.GregsPhone }, All(V(30, 30, 10, 40)),
                    shownEvidence: new[] { "morgan", "sam", "alex", "priya" }.ToDictionary(id => id, _ => new[] { Evidence.GregsPhone })),
                    signFinished: true, radioCalled: false, Ending.VotedOff, rivalRespect: 20),
                new DayThreePreset(new DayPreset("day3_mutiny", "Day 3: tyrant, mutiny brewing", 3, allClues, All(V(15, 20, 75, 85))),
                    signFinished: false, radioCalled: false, Ending.Mutiny, rivalRespect: 20),
                new DayThreePreset(new DayPreset("day3_takeover", "Day 3: Morgan runs the group", 3, new[] { Evidence.CutRope }, All(V(45, 35, 10, 30))),
                    signFinished: true, radioCalled: false, Ending.HostileTakeover, rivalRespect: 70),
                new DayThreePreset(new DayPreset("day3_radio", "Day 3: radio fixed, ship early", 3, allClues, All(V(55, 65, 10, 20))),
                    signFinished: false, radioCalled: true, Ending.Promoted, rivalRespect: 40),
                new DayThreePreset(new DayPreset("day3_no_signal", "Day 3: no sign, no radio (ship passes)", 3, allClues, All(V(50, 50, 10, 20))),
                    signFinished: false, radioCalled: false, Ending.WrongPerson, rivalRespect: 40)
            };
        }
    }
}
