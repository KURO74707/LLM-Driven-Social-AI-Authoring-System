using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

public sealed class PerceptionService : MonoBehaviour
{
    public GameSession game;
    private int mask;
    private void Awake() => mask = LayerMask.GetMask("Occluder");

    public static float Distance(Transform a, Transform b) =>
        Vector3.ProjectOnPlane(a.position - b.position, Vector3.up).magnitude;

    public bool Clear(Transform a, Transform b)
    {
        var head = Vector3.up * 1.6f;
        return !Physics.Linecast(a.position + head, b.position + head, mask, QueryTriggerInteraction.Ignore);
    }

    public bool Heard(Transform npc) => Perception.CanHear(Distance(game.player.transform, npc), game.director.Tuning);

    public bool Watched(Transform npc)
    {
        var p = game.view.WorldToViewportPoint(npc.position + Vector3.up);
        return Perception.PlayerWatches(p.x, p.y, p.z, Distance(game.player.transform, npc),
            Clear(game.player.transform, npc), game.director.Tuning);
    }

    public IReadOnlyList<string> WitnessesOf(SocialEventKind kind, Transform actor, string actorId)
    {
        var observers = game.bodies.Select(n => new Observer(n.Id, Distance(actor, n.transform), Clear(actor, n.transform)));
        return Perception.Witnesses(observers, kind, actorId, game.director.Tuning);
    }
}
