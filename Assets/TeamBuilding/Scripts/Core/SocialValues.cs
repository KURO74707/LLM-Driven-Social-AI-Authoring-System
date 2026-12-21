using System;

namespace TeamBuilding.Social
{
    /// <summary>The four values the Director scores. Each is directional: how one NPC feels about one other actor.</summary>
    public enum SocialValue { Trust, Respect, Fear, Anger }

    /// <summary>One NPC's feelings toward one other actor (the player or another NPC), each clamped to 0-100.</summary>
    [Serializable]
    public struct RelationshipValues
    {
        public const float Min = 0f;
        public const float Max = 100f;

        public float Trust;
        public float Respect;
        public float Fear;
        public float Anger;

        public RelationshipValues(float trust, float respect, float fear, float anger)
        {
            Trust = Clamp(trust);
            Respect = Clamp(respect);
            Fear = Clamp(fear);
            Anger = Clamp(anger);
        }

        public static RelationshipValues Default => new RelationshipValues(50, 50, 0, 10);

        public float Get(SocialValue value)
        {
            switch (value)
            {
                case SocialValue.Trust: return Trust;
                case SocialValue.Respect: return Respect;
                case SocialValue.Fear: return Fear;
                case SocialValue.Anger: return Anger;
                default: throw new ArgumentOutOfRangeException(nameof(value));
            }
        }

        public RelationshipValues With(SocialValue value, float score)
        {
            var copy = this;
            switch (value)
            {
                case SocialValue.Trust: copy.Trust = Clamp(score); break;
                case SocialValue.Respect: copy.Respect = Clamp(score); break;
                case SocialValue.Fear: copy.Fear = Clamp(score); break;
                case SocialValue.Anger: copy.Anger = Clamp(score); break;
                default: throw new ArgumentOutOfRangeException(nameof(value));
            }
            return copy;
        }

        public RelationshipValues Plus(SocialDelta delta) => new RelationshipValues(
            Trust + delta.Trust, Respect + delta.Respect, Fear + delta.Fear, Anger + delta.Anger);

        public static float Clamp(float value) => float.IsNaN(value) ? Min : Math.Max(Min, Math.Min(Max, value));

        public override string ToString() => $"T{Trust:0} R{Respect:0} F{Fear:0} A{Anger:0}";
    }

    /// <summary>A change to the four values. Unclamped; clamping happens when applied.</summary>
    [Serializable]
    public struct SocialDelta
    {
        public float Trust;
        public float Respect;
        public float Fear;
        public float Anger;

        public SocialDelta(float trust, float respect, float fear, float anger)
        {
            Trust = trust;
            Respect = respect;
            Fear = fear;
            Anger = anger;
        }

        public static SocialDelta Zero => default;

        public bool IsZero => Trust == 0 && Respect == 0 && Fear == 0 && Anger == 0;

        public SocialDelta Scaled(float factor) => new SocialDelta(Trust * factor, Respect * factor, Fear * factor, Anger * factor);

        public SocialDelta Capped(float limit) => new SocialDelta(Cap(Trust, limit), Cap(Respect, limit), Cap(Fear, limit), Cap(Anger, limit));

        private static float Cap(float value, float limit) => Math.Max(-limit, Math.Min(limit, value));

        public override string ToString() => $"T{Trust:+0;-0;0} R{Respect:+0;-0;0} F{Fear:+0;-0;0} A{Anger:+0;-0;0}";
    }
}
