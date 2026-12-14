using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    public enum Willingness { Refuse, Reluctant, Help }

    /// <summary>Deterministic social rules from the design doc. The LLM scores events; these rules decide consequences.</summary>
    public static class SocialRules
    {
        /// <summary>
        /// Turns a Director base delta into the delta actually applied, using the multiplier and the NPC's traits.
        /// <paramref name="isPublic"/> means other NPCs witnessed the event, which is when pride matters.
        /// </summary>
        public static SocialDelta ScaleForTraits(SocialDelta baseDelta, PersonalityTraits traits, bool isPublic, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var d = baseDelta.Scaled(tuning.DeltaMultiplier);

            // Courage: brave NPCs absorb less fear; what they don't fear becomes anger.
            if (d.Fear > 0)
            {
                float keep = Math.Max(0f, 1f - (traits.Courage - 1) * tuning.CourageFearReductionPerPoint);
                float converted = d.Fear * (1f - keep);
                d.Fear *= keep;
                d.Anger += converted;
            }

            // Agreeableness: easygoing NPCs anger less.
            if (d.Anger > 0)
                d.Anger *= Math.Max(0f, 1f - (traits.Agreeableness - 3) * tuning.AgreeablenessAngerReductionPerPoint);

            // Pride: public humiliation stings more, public praise lands harder.
            if (isPublic)
            {
                float pride = Math.Max(tuning.PrideMinimumFactor, 1f + (traits.Pride - 3) * tuning.PridePublicFactorPerPoint);
                if (d.Anger > 0) d.Anger *= pride;
                if (d.Respect > 0) d.Respect *= pride;
            }

            return d.Capped(tuning.MaxChangePerEvent);
        }

        /// <summary>Evening: part of every fear above the threshold turns into anger (fear breeds resentment).</summary>
        public static void ApplyEveningFearDecay(SocialGraph graph, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            foreach (var npc in graph.Npcs.ToList())
                foreach (var subject in graph.ActorIds.Where(id => id != npc.Id).ToList())
                {
                    var v = graph.Get(npc.Id, subject);
                    if (v.Fear <= tuning.FearDecayThreshold) continue;
                    float converted = (v.Fear - tuning.FearDecayThreshold) * tuning.FearToAngerFraction;
                    graph.Set(npc.Id, subject, new RelationshipValues(v.Trust, v.Respect, v.Fear - converted, v.Anger + converted));
                }
        }

        /// <summary>
        /// Campfire: each NPC's Trust and Respect toward the player drift toward the opinions of higher-status NPCs.
        /// Computed from a snapshot so the result does not depend on iteration order.
        /// </summary>
        public static void ApplyStatusSpread(SocialGraph graph, IEnumerable<string> presentNpcIds, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var present = presentNpcIds.Where(graph.IsNpc).Distinct().ToList();
            var snapshot = present.ToDictionary(id => id, graph.TowardPlayer);
            foreach (var listener in present)
            {
                var me = graph.GetNpc(listener);
                float trustShift = 0, respectShift = 0;
                foreach (var speaker in present)
                {
                    if (speaker == listener) continue;
                    int gap = graph.GetNpc(speaker).Status - me.Status;
                    if (gap <= 0) continue;
                    float pull = gap * tuning.StatusSpreadPerPoint;
                    trustShift += Toward(snapshot[listener].Trust, snapshot[speaker].Trust, pull);
                    respectShift += Toward(snapshot[listener].Respect, snapshot[speaker].Respect, pull);
                }
                if (trustShift != 0 || respectShift != 0)
                    graph.Apply(listener, graph.PlayerId, new SocialDelta(trustShift, respectShift, 0, 0));
            }
        }

        private static float Toward(float from, float to, float maxStep)
        {
            float diff = to - from;
            return Math.Sign(diff) * Math.Min(Math.Abs(diff), maxStep);
        }

        /// <summary>Willingness score for a job request from <paramref name="requesterId"/> (usually the player).</summary>
        /// <param name="agendaFit">-1 when the job works against the NPC's agenda, 0 neutral, +1 when it serves it.</param>
        public static float WillingnessScore(RelationshipValues v, bool watched, int agendaFit, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            float score = tuning.WillingTrustWeight * v.Trust + tuning.WillingRespectWeight * v.Respect
                + (watched ? tuning.WillingFearWeight * v.Fear : 0f)
                + Math.Sign(agendaFit) * tuning.AgendaFitBonus
                - tuning.WillingAngerPenalty * Math.Max(0f, v.Anger - tuning.WillingAngerThreshold);
            return score;
        }

        public static Willingness Classify(float score, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            if (score >= tuning.WillingHelpThreshold) return Willingness.Help;
            if (score >= tuning.WillingReluctantThreshold) return Willingness.Reluctant;
            return Willingness.Refuse;
        }

        /// <summary>Respect holds when you look away; fear does not.</summary>
        public static bool KeepsWorkingUnsupervised(RelationshipValues v, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            return v.Respect >= tuning.UnsupervisedMinRespect || v.Trust >= tuning.UnsupervisedMinTrust;
        }
    }
}
