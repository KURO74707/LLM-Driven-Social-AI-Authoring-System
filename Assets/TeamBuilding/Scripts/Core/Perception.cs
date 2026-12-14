using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>What one NPC can perceive of an actor right now. Runtime fills it from positions and raycasts.</summary>
    public readonly struct Observer
    {
        public readonly string NpcId;
        public readonly float Distance;
        public readonly bool HasLineOfSight;

        public Observer(string npcId, float distance, bool hasLineOfSight)
        {
            NpcId = npcId;
            Distance = distance;
            HasLineOfSight = hasLineOfSight;
        }
    }

    /// <summary>Who witnesses an event. Words travel by earshot; physical acts need sight.</summary>
    public static class Perception
    {
        public static bool CanHear(float distance, SocialTuning tuning) =>
            distance >= 0 && distance <= (tuning ?? new SocialTuning()).HearingRadius;

        public static bool CanSee(float distance, bool hasLineOfSight, SocialTuning tuning) =>
            hasLineOfSight && distance >= 0 && distance <= (tuning ?? new SocialTuning()).SightRadius;

        /// <summary>Dialogue is heard within earshot. Every other event kind is seen.</summary>
        public static bool Perceives(Observer observer, SocialEventKind kind, SocialTuning tuning) =>
            kind == SocialEventKind.Dialogue
                ? CanHear(observer.Distance, tuning)
                : CanSee(observer.Distance, observer.HasLineOfSight, tuning);

        public static IReadOnlyList<string> Witnesses(IEnumerable<Observer> observers, SocialEventKind kind, string actorId, SocialTuning tuning) =>
            (observers ?? Enumerable.Empty<Observer>())
                .Where(o => o.NpcId != actorId && Perceives(o, kind, tuning))
                .Select(o => o.NpcId).Distinct().ToList();
    }
}
