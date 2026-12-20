using System.Collections;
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
    public EvidencePickup campPickup;
    public ForageSpot Spot { get; private set; }

    private void Awake()
    {
        Spot = new ForageSpot(name, supply, units, name.Replace('_', ' '),
            clueId: campPickup ? campPickup.clue.id : null, refillsDaily: refills);
    }

    private bool Take(GameSession game, PrototypeRun run, string actor)
    {
        if (!run.Stash.Gather(Spot, actor, run.Day)) return false;
        if (run.Stash.Remaining(Spot) == 0) sign.sharedMaterial = emptyMaterial;
        game.app.RefreshQuota();
        return true;
    }

    public void Gather(GameSession game, PrototypeRun run)
    {
        if (!Take(game, run, GameSession.Player)) return;
        game.Chat.Narrate($"+1 {supply}");
        if (campPickup) game.inventory.Add(campPickup.clue.ToClueInfo());
    }

    public IEnumerator FetchRope(GameSession game, PrototypeRun run)
    {
        var morgan = game.Body("morgan");
        while (game.Seconds < game.Rules.RopeFetchSeconds || morgan.OnTrip)
        {
            if (run.Stash.Remaining(Spot) == 0) yield break;
            yield return null;
        }
        if (!morgan.agent.isOnNavMesh) yield break;
        morgan.TravelTo(transform.position, transform);
        while (!morgan.Arrived && run.Stash.Remaining(Spot) > 0) yield return null;

        // The player can still win the race to the lookout. Only one Gather can succeed.
        if (Take(game, run, morgan.Id))
        {
            run.Ledger.RecordNpcAct(morgan.Id, "fetched the rope you never went for");
            morgan.TravelTo(campPickup.transform.position, campPickup.transform);
            while (!morgan.Arrived) yield return null;
            campPickup.gameObject.SetActive(true);
            game.app.Notify("Morgan brought back half a rope. Check the supplies at camp.");
        }
        morgan.ResumeActivity();
    }
}
