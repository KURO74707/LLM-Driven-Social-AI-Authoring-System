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

    public bool Watched(NpcBody npc) => Watched(npc, out _);

    private bool Watched(NpcBody npc, out Vector3 viewport) =>
        Watched(npc.transform, npc.Head.position, out viewport);

    public bool Watched(Transform subject, Vector3 head, out Vector3 viewport)
    {
        var listener = Observe(null, subject, head, out viewport);
        return Perception.PlayerWatches(viewport.x, viewport.y, viewport.z,
            listener.Distance, listener.HasLineOfSight, game.director.Tuning);
    }

    public Listener[] Listeners() =>
        game.bodies.Select(n => Observe(n.Id, n.transform, n.Head.position, out _)).ToArray();

    private Listener Observe(string id, Transform subject, Vector3 head, out Vector3 viewport)
    {
        var view = game.view;
        var player = game.player.transform;
        viewport = view.WorldToViewportPoint(head);
        // The shoulder camera can see a strip of ground behind the avatar.
        bool clear = Vector3.Dot(player.forward, subject.position - player.position) >= 0 &&
            !Physics.Linecast(view.transform.position, head, mask, QueryTriggerInteraction.Ignore);
        return new Listener(id, viewport.x, viewport.y, viewport.z, Distance(player, subject), clear);
    }

    public NpcBody InteractionTarget()
    {
        var player = game.player.transform;
        NpcBody target = null;
        float best = float.PositiveInfinity;
        foreach (var npc in game.bodies)
        {
            if (Vector3.Distance(player.position, npc.transform.position) > game.Rules.ShoveReach ||
                !Watched(npc, out var viewport) || !Clear(player, npc.transform)) continue;
            float score = Perception.AimDistanceSquared(viewport.x, viewport.y, game.view.aspect);
            if (score >= best) continue;
            best = score;
            target = npc;
        }
        return target;
    }

    public IReadOnlyList<string> WitnessesOf(SocialEventKind kind, Transform actor, string actorId)
    {
        var observers = game.bodies.Select(n => new Observer(n.Id, Distance(actor, n.transform), Clear(actor, n.transform)));
        return Perception.Witnesses(observers, kind, actorId, game.director.Tuning);
    }
}
