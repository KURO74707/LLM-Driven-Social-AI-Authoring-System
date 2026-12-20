using UnityEngine;

// Placed by the island grey box builder (Team Building > Build Island Grey Box) for the test HUD.
// Grey box only: the real day scenes use NpcBody and the Core spot data instead.

/// <summary>A world-space label that always faces the camera.</summary>
public sealed class GreyboxLabel : MonoBehaviour
{
    [Tooltip("Shrink close-up signs so their text stays clear of the HUD.")]
    public float fullSizeDistance = 8f;

    private void LateUpdate()
    {
        var view = Camera.main;
        if (!view) return;
        var offset = transform.position - view.transform.position;
        if (offset.sqrMagnitude > 0) transform.rotation = Quaternion.LookRotation(offset);
        transform.localScale = Vector3.one * Mathf.Clamp01(offset.magnitude / Mathf.Max(.01f, fullSizeDistance));
    }
}
