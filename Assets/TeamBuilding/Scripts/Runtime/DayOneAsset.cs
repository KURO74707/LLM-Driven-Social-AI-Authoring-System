using UnityEngine;
using TeamBuilding.Social;

[CreateAssetMenu(menuName = "Team Building/Day One")]
public sealed class DayOneAsset : ScriptableObject
{
    public ArtStyleSettings art;
    public IslandTuning tuning = new();
    public string jobId, saved, lost, scared, impressed, neutral;
    public float fear, respect;
    public string BodyLanguage(RelationshipValues v) =>
        DayOneRules.BodyLanguage(v, fear, respect, scared, impressed, neutral);
}
