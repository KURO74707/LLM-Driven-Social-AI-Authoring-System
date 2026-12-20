using UnityEngine;

// Placed by the island grey box builder (Team Building > Build Island Grey Box) for the test HUD.
// Grey box only: the real day scenes use NpcBody and the Core spot data instead.

/// <summary>The centre of an overheard talk (T1-T5), used for the earshot readout.</summary>
public sealed class GreyboxTalkSpot : MonoBehaviour
{
    public string talkId;
    public string label;
}
