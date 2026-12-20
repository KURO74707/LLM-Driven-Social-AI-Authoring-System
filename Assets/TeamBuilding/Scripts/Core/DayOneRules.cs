using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    [Serializable]
    public sealed class IslandTuning
    {
        public float WalkSpeed = 5, LookSensitivity = .14f, Gravity = 20;
        public float CameraHeight = 1.6f, ShoulderOffset = .5f, CameraDistance = 2.2f;
        public float CameraRadius = .2f, CameraFov = 58, InitialPitch = 10;
        public const float MaxCameraDistance = 2.5f;
        public const float MinPitch = -25, MaxPitch = 40;
        public const float MinFov = 55, MaxFov = 60;
        public float ShoveReach = 1.5f, ShoveDistance = 1.5f, StumbleSeconds = .3f;
        public float FaceRange = 4, AvoidDistance = 6, SpeechSeconds = 4;
        public float ConversationTurnSeconds = .3f;
        public float ForageSeconds = 1.5f;
        public float TalkWaitSeconds = 30f;
        public float RopeFetchSeconds = 240f;
        public float PickupRange = 2, JobStartRange = 5, PushTolerance = .85f, KeepAwayFromCrate = 3;
        public int RequiredBodies = 2;
        public float HaulSeconds = 90;
    }

    public static class DayOneRules
    {
        public static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name)
            && name.Trim().Length <= 16 && name.All(c => c == ' ' || char.IsLetter(c));

        public static bool CanSend(string line, int max, bool exhausted, bool showing)
            => showing && string.IsNullOrWhiteSpace(line) || !exhausted && PlayerLine.IsValid(line, max);

        public static bool KnowsEvent(SocialEvent e, string id) => e.ActorId == id || e.WitnessIds.Contains(id);

        public static string BodyLanguage(RelationshipValues values, float fear, float respect,
            string scared, string impressed, string neutral) =>
            values.Fear >= fear ? scared : values.Respect >= respect ? impressed : neutral;

        public static NpcBehavior Assignment(Willingness willingness) =>
            willingness == Willingness.Refuse ? NpcBehavior.Idle : NpcBehavior.Push;
    }

    public sealed class PendingEvents
    {
        private readonly List<SocialEvent> items = new();
        public bool Full => items.Count >= 4;
        public bool Empty => items.Count == 0;
        public bool Enqueue(SocialEvent e)
        {
            if (Full)
            {
                int index = items.FindIndex(x => !x.IsWords &&
                    !(x.Kind == SocialEventKind.ShowEvidence && !string.IsNullOrWhiteSpace(x.Content)));
                if (index < 0) return false;
                items.RemoveAt(index);
            }
            items.Add(e);
            return true;
        }

        public SocialEvent Take()
        {
            if (items.Count == 0) return null;
            var e = items[0];
            items.RemoveAt(0);
            return e;
        }
    }
}
