namespace TeamBuilding.Social
{
    /// <summary>Behaviors an NPC body can run. Runtime implements them with NavMesh and physics.</summary>
    public enum NpcBehavior
    {
        Idle,
        Push,
        Avoid,
        Shove,
        KeepAway,
        Follow,
        WalkOff
    }

    /// <summary>Maps replies and feelings to body behavior. Code owns this; the LLM only picks an allowed action_type.</summary>
    public static class NpcBehaviorRules
    {
        /// <summary>
        /// The behavior an accepted reply asks for. Null action_type keeps <paramref name="current"/>.
        /// Push without an active job falls back to Idle.
        /// </summary>
        public static NpcBehavior FromActionType(string actionType, NpcBehavior current, bool jobActive)
        {
            switch (actionType)
            {
                case null: return current;
                case NpcAction.Push: return jobActive ? NpcBehavior.Push : NpcBehavior.Idle;
                case NpcAction.Avoid: return NpcBehavior.Avoid;
                case NpcAction.Attack: return NpcBehavior.Shove;
                case NpcAction.Idle: return NpcBehavior.Idle;
                default: return current;
            }
        }

        /// <summary>The fear tell: a frightened NPC keeps their distance from the player when not busy.</summary>
        public static bool ShouldKeepAway(RelationshipValues towardPlayer, NpcBehavior current, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            return towardPlayer.Fear >= tuning.FearKeepAwayThreshold
                && (current == NpcBehavior.Idle || current == NpcBehavior.KeepAway);
        }

        /// <summary>
        /// Whether an NPC assigned to a job keeps pushing this frame. Respect holds when the player looks away;
        /// fear does not. A refusing NPC never pushes.
        /// </summary>
        public static bool KeepsPushing(RelationshipValues towardPlayer, Willingness willingness, bool playerCanSeeThem, SocialTuning tuning)
        {
            if (willingness == Willingness.Refuse) return false;
            return playerCanSeeThem || SocialRules.KeepsWorkingUnsupervised(towardPlayer, tuning);
        }

        /// <summary>Effort for <see cref="JobState.Tick"/>: 1 for willing, ReluctantWorkRate for reluctant.</summary>
        public static float Effort(Willingness willingness, SocialTuning tuning) =>
            willingness == Willingness.Help ? 1f
            : willingness == Willingness.Reluctant ? (tuning ?? new SocialTuning()).ReluctantWorkRate
            : 0f;
    }
}
