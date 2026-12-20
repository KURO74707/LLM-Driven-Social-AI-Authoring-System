using UnityEngine;

// Placed by the island grey box builder (Team Building > Build Island Grey Box) for the test HUD.
// Grey box only: the real day scenes use NpcBody and the Core spot data instead.

/// <summary>A world-space label that always faces the camera.</summary>
public sealed class GreyboxLabel : MonoBehaviour
{
    private void LateUpdate()
    {
        var view = Camera.main;
        if (view) transform.rotation = Quaternion.LookRotation(transform.position - view.transform.position);
    }
}
