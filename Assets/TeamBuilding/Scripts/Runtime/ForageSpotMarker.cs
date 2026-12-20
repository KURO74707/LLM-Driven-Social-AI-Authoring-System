using TeamBuilding.Social;
using UnityEngine;

/// <summary>Scene binding for a single supply source. Remaining units live in the run's stash.</summary>
public sealed class ForageSpotMarker : MonoBehaviour
{
    public Supply supply;
    public int units;
    public bool refills;
    public Renderer sign;
    public Material emptyMaterial;
    public ClueDefinitionAsset clue;
    public ForageSpot Spot { get; private set; }

    private void Awake()
    {
        Spot = new ForageSpot(name, supply, units, name.Replace('_', ' '),
            clueId: clue ? clue.id : null, refillsDaily: refills);
    }

    public void Gather(GameSession game, PrototypeRun run)
    {
        if (!run.Stash.Gather(Spot, GameSession.Player, run.Day)) return;
        if (run.Stash.Remaining(Spot) == 0) sign.sharedMaterial = emptyMaterial;
        game.Chat.Narrate($"+1 {supply}");
        if (Spot.ClueId == Evidence.CutRope && game.inventory.Add(clue.ToClueInfo()))
            run.Milestone(IslandTalkContent.RopeFound);
    }
}
