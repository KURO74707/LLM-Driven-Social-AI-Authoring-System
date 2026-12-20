using System;

namespace TeamBuilding.Social
{
    /// <summary>Every number a designer tunes, in one place. The defaults match the design doc.</summary>
    [Serializable]
    public sealed class SocialTuning
    {
        // Director deltas
        public int DirectorDeltaRange = 10;        // Director returns base integers in -range..range
        public float DeltaMultiplier = 2.5f;       // Unity scales base deltas by this
        public float MaxChangePerEvent = 30f;      // after scaling and traits
        public int HotButtonMinAngerDelta = 3;     // a hot button only counts if the Director's base anger delta is at least this

        // Traits
        public float CourageFearReductionPerPoint = 0.2f;   // courage 1 keeps 100% of fear gains, 5 keeps 20%
        public float PridePublicFactorPerPoint = 0.5f;      // pride 5 doubles public anger/respect gains, pride 1 zeroes them (floored)
        public float PrideMinimumFactor = 0.25f;
        public float AgreeablenessAngerReductionPerPoint = 0.15f;

        // Evening fear decay
        public float FearDecayThreshold = 40f;
        public float FearToAngerFraction = 0.2f;

        // Status spread at the campfire
        public float StatusSpreadPerPoint = 3f;

        // Willingness to help with a job
        public float WillingTrustWeight = 0.35f;
        public float WillingRespectWeight = 0.35f;
        public float WillingFearWeight = 0.3f;
        public float WillingAngerPenalty = 0.5f;
        public float WillingAngerThreshold = 50f;
        public float AgendaFitBonus = 20f;
        public float WillingHelpThreshold = 50f;
        public float WillingReluctantThreshold = 30f;

        // Working while the player is away
        public float UnsupervisedMinRespect = 50f;
        public float UnsupervisedMinTrust = 60f;

        // Physical reactions to an event
        public float AttackMinAnger = 80f;          // shoving back needs this much anger AND a shove or verified hot button
        public float AttackMaxFear = 60f;           // too scared to fight back above this
        public float AvoidMinFear = 50f;
        public float AvoidMinAnger = 70f;

        // Perception (metres)
        public float HearingRadius = 8f;            // normal speaking voice
        public float SightRadius = 20f;             // physical acts need line of sight too
        public float ScreenEdgeMargin = 0.05f;      // an NPC must be this far inside the screen edge to count as watched
        public float MuffledRadius = 14f;           // beyond earshot but within this, speech shows as muffled fragments

        // Face-to-face chat box (bottom left)
        public float AddressAimRadius = 0.2f;       // screen heights from centre: look at someone to talk to them
        public float ChatLineSeconds = 8f;          // closed box: a line stays fully visible this long
        public float ChatFadeSeconds = 2f;          // then fades out over this long
        public int ChatVisibleLines = 6;            // closed box shows at most this many recent lines
        public int ChatHistoryLines = 100;          // open box scrolls back this far

        // Autonomous NPC behavior
        public float FearKeepAwayThreshold = 60f;   // fear tell: stays at least KeepAwayDistance from the player
        public float KeepAwayDistance = 3f;

        // Jobs
        public float JobReportIntervalSeconds = 45f;   // how often the player's share of the work becomes a social event
        public float WorkAlongsideMinShare = 0.5f;     // share of the interval the player must have pushed to count as working alongside
        public float ReluctantWorkRate = 0.5f;         // reluctant NPCs push at half strength

        // Day 0 -> Day 1 carry-over
        public float CarryOverCap = 15f;           // max change per value carried into Day 1
        public float CarryOverNoteThreshold = 5f;  // smaller changes get no end-of-day line
        public int CarryOverMaxNotes = 3;

        // Day 1
        public int DayOneLineBudget = 8;
        public float DayOneTideSeconds = 360f;

        // Day 2 (SOS sign)
        public int DayTwoLineBudget = 8;
        public float DayTwoSunsetSeconds = 420f;   // all logs must be placed before sunset

        // Evening campfire
        public int CampfireLineBudget = 5;
        public float GossipStrength = 0.5f;         // a retold act lands at this fraction of what the witness felt...
        public float GossipMinTrust = 30f;          // ...times the listener's Trust in the teller / 100; below this they don't believe it
        public float GossipMinChange = 6f;          // only acts that moved the witness at least this much (largest single value) get retold
        public int GossipMaxPerListener = 2;        // each NPC hears at most this many stories per evening

        // Survival (shared stash, daily quota, dinner)
        public float QuotaMissRespect = 5f;             // per missed supply at sunset, every NPC toward the player
        public float QuotaMissAnger = 3f;
        public float RationFedTrust = 3f;
        public float RationSkippedTrust = 10f;
        public float RationSkippedAnger = 15f;
        public float RationDeliberateFear = 10f;        // left out while a ration was still left over
        public float RationWitnessFear = 4f;            // every other NPC at the fire, per person starved on purpose
        public float RationLeaderSacrificeRespect = 8f; // the player skips their own ration while someone is short
        public float NpcForageSeconds = 20f;            // an NPC gathers one unit this often while working
        public int CampfireFirewood = 3;                // wood the evening fire burns
        public float ColdNightAnger = 5f;               // no fire: every NPC at camp, toward the player
        public float ColdNightRespect = 3f;
        public int ColdNightLinePenalty = 2;            // fewer debrief lines on a cold night

        // Key items
        public float RadioRescueRespect = 5f;           // every NPC, when the player gets the radio working
        public float RadioCulpritFear = 10f;            // the culprit, who hid the battery

        // NPC-to-NPC talks the player can overhear
        public float ConversationLineSeconds = 3f;
        public float CandorNoticeRadius = 10f;          // a speaker who sees the player this close...
        public float CandorMinTrust = 60f;              // ...switches to cover lines unless they trust the player this much
        public float NpcViewAngle = 140f;               // degrees: a talking NPC only notices the player inside this cone (sneak up from behind)

        // Private talks (pull aside, DMs) and leaks
        public float PullAsideMinTrust = 45f;
        public float PullAsideMinRespect = 55f;
        public float PullAsideMinFear = 50f;            // comes along, but nervous
        public float WhisperRadius = 3f;                // private lines are heard only this close
        public float PrivateTalkMinDistance = 12f;      // from everyone else before the talk counts as private
        public int PrivateTalkMaxLines = 4;
        public int PrivateSuspicionThreshold = 2;       // sightings of the player alone with the same partner
        public float PrivateSuspicionTrust = 6f;        // observer toward the player, per sighting from the threshold on
        public float PrivateSuspicionAnger = 4f;
        public float PrivateSuspicionPartnerTrust = 5f; // observer toward the partner
        public float LeakMaxTrust = 35f;                // a partner below this Trust in the player passes it on...
        public float LeakMinAnger = 70f;                // ...or one at least this angry
        public float LeakToGroupMinAnger = 85f;         // a DM partner this angry posts it to the group chat
        public float LeakTrust = 8f;                    // listener's Trust lost toward the player; doubled if they were named

        // Day 3 (ship, boat, accusation, vote)
        public int DayThreeLineBudget = 8;
        public float DayThreeShipSeconds = 240f;        // the ship appears this far into Day 3...
        public float RadioShipSeconds = 30f;            // ...or this early if the radio called for rescue
        public float ShipInSightSeconds = 90f;          // window to signal it (flare) before it passes
        public float ShipMissedAnger = 8f;              // nobody signalled: it passes and comes back at dusk; every NPC toward the player
        public float ShipMissedRespect = 6f;
        public int BoatBodies = 3;
        public float BoatSecondsAtRequiredEffort = 30f;
        public int AccusationLineBudget = 3;            // the player's case at the boat
        public float VoteFollowRespect = 60f;           // an NPC votes with the player at this Respect...
        public float VoteFollowFear = 60f;              // ...or this Fear; otherwise they vote their own suspicion
        public float MutinyMinFear = 60f;               // group average toward the player
        public float MutinyMinAnger = 70f;
        public float PromotedMinRespect = 60f;          // group average, right person accused

        // Player input
        public int MaxWordsPerLine = 15;
        public int MaxResponders = 2;
    }
}
