using TeamBuilding.Social;
using UnityEngine;

public sealed class EvidencePickup : MonoBehaviour
{
    public ClueDefinitionAsset clue;
    public void Collect(EvidenceInventory inventory)
    {
        if (inventory.Add(clue.ToClueInfo())) gameObject.SetActive(false);
    }
}
