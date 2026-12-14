using System;

namespace TeamBuilding.Social
{
    [Serializable]
    public sealed class DayZeroTuning
    {
        public float WalkMetres = 3, LookDegrees = 90, PushSeconds = 2, HaulSeconds = 14;
        public float FireRadius = 4, SeatTolerance = 1, StatementSeconds = 3;
        public float ArgumentSeconds = 8, CrouchSeconds = 6, ExitSeconds = 3;
        public float BoatSpeed = 4, FadeSeconds = .35f;
    }
}
