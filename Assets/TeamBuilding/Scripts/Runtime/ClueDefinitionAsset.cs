using TeamBuilding.Social;
using UnityEngine;

[CreateAssetMenu(menuName = "Team Building/Clue")]
public sealed class ClueDefinitionAsset : ScriptableObject
{
    public string id, displayName;
    [TextArea] public string description;
    public bool revealsPlayerSecret;
    public ClueInfo ToClueInfo() => new(id, displayName, description, revealsPlayerSecret);
}
