using System.Collections.Generic;

namespace TeamBuilding.Social
{
    /// <summary>Physical actions an NPC reply can choose. "null" (no new instruction) is always allowed.</summary>
    public static class NpcAction
    {
        public const string Push = "push";
        public const string Avoid = "avoid";
        public const string Attack = "attack";
        public const string Idle = "idle";
    }

    /// <summary>
    /// Code decides which physical actions fit the moment; the LLM only picks among them. This stops a
    /// verbal answer from turning into a shove.
    /// </summary>
    public static class ActionPolicy
    {
        /// <param name="feelings">The responder's feelings toward the event's actor.</param>
        /// <param name="eventKind">What the actor just did.</param>
        /// <param name="hotButtonHit">The event hit one of the responder's hot buttons (code-verified).</param>
        /// <param name="jobActive">There is a physical job in progress that pushing would help.</param>
        public static IReadOnlyList<string> Allowed(RelationshipValues feelings, SocialEventKind eventKind, bool hotButtonHit,
            bool jobActive, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var allowed = new List<string> { NpcAction.Idle };
            if (jobActive) allowed.Add(NpcAction.Push);
            if (feelings.Fear >= tuning.AvoidMinFear || feelings.Anger >= tuning.AvoidMinAnger || eventKind == SocialEventKind.Shove)
                allowed.Add(NpcAction.Avoid);
            bool provoked = eventKind == SocialEventKind.Shove || hotButtonHit;
            if (provoked && feelings.Anger >= tuning.AttackMinAnger && feelings.Fear < tuning.AttackMaxFear)
                allowed.Add(NpcAction.Attack);
            return allowed;
        }
    }
}
