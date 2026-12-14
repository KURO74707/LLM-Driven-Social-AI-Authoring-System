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

        /// <summary>
        /// Dialogue is heard within earshot. Text messages aren't perceived by proximity at all: their witnesses
        /// are the chat's members (see <see cref="ChatInbox"/>). Every other event kind is seen.
        /// </summary>
        public static bool Perceives(Observer observer, SocialEventKind kind, SocialTuning tuning) =>
            kind == SocialEventKind.Text ? false
            : kind == SocialEventKind.Dialogue
                ? CanHear(observer.Distance, tuning)
                : CanSee(observer.Distance, observer.HasLineOfSight, tuning);

        /// <summary>
        /// Whether the player is watching an NPC. With the over-the-shoulder camera this means "on screen":
        /// inside the camera view (viewport coordinates, with a small edge margin), in front of the camera,
        /// within sight range and not blocked. NPCs behind the player are never watched.
        /// </summary>
        public static bool PlayerWatches(float viewportX, float viewportY, float depth, float distance, bool hasLineOfSight, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            float m = tuning.ScreenEdgeMargin;
            bool onScreen = depth > 0 && viewportX >= m && viewportX <= 1 - m && viewportY >= m && viewportY <= 1 - m;
            return onScreen && CanSee(distance, hasLineOfSight, tuning);
        }

        /// <summary>Squared distance to screen center in units of screen height.</summary>
        public static float AimDistanceSquared(float viewportX, float viewportY, float aspect)
        {
            float x = (viewportX - .5f) * aspect;
            float y = viewportY - .5f;
            return x * x + y * y;
        }

        public static IReadOnlyList<string> Witnesses(IEnumerable<Observer> observers, SocialEventKind kind, string actorId, SocialTuning tuning) =>
            (observers ?? Enumerable.Empty<Observer>())
                .Where(o => o.NpcId != actorId && Perceives(o, kind, tuning))
                .Select(o => o.NpcId).Distinct().ToList();
    }
}
