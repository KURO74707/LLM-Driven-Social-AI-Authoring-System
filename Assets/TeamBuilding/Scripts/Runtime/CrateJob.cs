using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

public sealed class CrateJob : MonoBehaviour
{
    public GameSession game;
    public BoxCollider[] points;
    public Transform drop, tide;
    public JobState State { get; private set; }
    private readonly Dictionary<string, float> effort = new();
    private readonly Dictionary<NpcBody, BoxCollider> slots = new();
    private Vector3 start, waterStart;
    public float Effort => JobState.Effort(effort);
    public bool Active => game.director.JobInProgress;

    private void Start()
    {
        start = transform.position;
        waterStart = tide.position;
        State = new JobState(game.day.jobId, game.Rules.RequiredBodies, game.Rules.HaulSeconds);
    }

    // Query the authored trigger volumes directly so a press works on the entry frame.
    public BoxCollider PlayerPoint()
    {
        Vector3 p = game.player.transform.position + Vector3.up;
        foreach (var point in points)
            if (point.ClosestPoint(p) == p) return point;
        return null;
    }

    public void Begin()
    {
        if (Active) return;
        game.director.JobInProgress = true;
        game.director.Scene = "Day 1. The crew is hauling the supply crate uphill before high tide.";
        foreach (var body in game.bodies) body.Assign();
    }

    public void Release(NpcBody body) => slots.Remove(body);

    public Transform Reserve(NpcBody body)
    {
        var held = game.player.Pushing ? PlayerPoint() : null;
        if (slots.TryGetValue(body, out var existing) && existing != held) return existing.transform;
        Release(body);
        var free = points.FirstOrDefault(p => p != held && !slots.ContainsValue(p));
        if (!free) return null;
        slots[body] = free;
        return free.transform;
    }

    public void Advance(float dt)
    {
        tide.position = Vector3.Lerp(waterStart, start, game.Seconds / game.director.Tuning.DayOneTideSeconds);
        if (!Active) return;
        effort.Clear();
        var held = game.player.Pushing ? PlayerPoint() : null;
        if (held) effort[GameSession.Player] = 1;
        foreach (var pair in slots)
            if (pair.Value != held && pair.Key.WorkRate > 0 &&
                PerceptionService.Distance(pair.Key.transform, pair.Value.transform) <= game.Rules.PushTolerance)
                effort[pair.Key.Id] = pair.Key.WorkRate;

        State.Tick(dt, effort, GameSession.Player);
        var next = Vector3.Lerp(start, drop.position, State.Progress);
        transform.position = next;
        if (held) game.player.Carry(held.transform.position);
        Report(false);
    }

    private void Report(bool force)
    {
        var kind = State.TakeLeadershipReport(game.director.Tuning, force);
        if (kind.HasValue) game.events.Post(kind.Value, GameSession.Player);
    }

    public void Finish()
    {
        Report(true);
        game.director.JobInProgress = false;
        if (State.IsComplete) return;
        game.events.Post(SocialEventKind.LeadFromBack, GameSession.Player, origin: transform);
        gameObject.SetActive(false);
    }
}
