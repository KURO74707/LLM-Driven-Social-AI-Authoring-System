using UnityEngine;

// Placed by the island grey box builder (Team Building > Build Island Grey Box) for the test HUD.
// Grey box only: the real day scenes use NpcBody and the Core spot data instead.

/// <summary>A stand-in for one NPC in an overheard talk. Eyes at <see cref="eyeHeight"/>, looking along +Z.</summary>
public sealed class GreyboxStandIn : MonoBehaviour
{
    public string talkId;
    public string npcName;
    public float eyeHeight = 1.6f;
    public Vector3 Eyes => transform.position + Vector3.up * eyeHeight;
}
