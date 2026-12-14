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

        // Player input
        public int MaxWordsPerLine = 15;
        public int MaxResponders = 2;
    }
}
