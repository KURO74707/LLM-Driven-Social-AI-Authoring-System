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

        // Player input
        public int MaxWordsPerLine = 15;
        public int MaxResponders = 2;
    }
}
