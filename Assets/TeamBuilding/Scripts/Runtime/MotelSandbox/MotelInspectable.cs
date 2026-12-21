using UnityEngine;

namespace MotelSandbox
{
    /// <summary>Something the player can inspect with E. Holds a clue id from <c>MotelCast.Clues</c>.</summary>
    public sealed class MotelInspectable : MonoBehaviour
    {
        public string clueId;
        public string prompt = "Inspect";
        [Tooltip("Hide the object once picked up (the business card).")]
        public bool hideWhenFound;
    }
}
