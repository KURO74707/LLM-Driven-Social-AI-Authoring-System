using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.AI;

public sealed class NpcBody : MonoBehaviour
{
    public GameSession game;
    public NpcDefinitionAsset definition;
    public NavMeshAgent agent;
    public TextMesh label, bubble;
    public Transform model;
    public int agendaFit;
    public string Id => definition.id;
    public NpcBehavior Behavior { get; private set; }
    public float WorkRate { get; private set; }
    public Willingness Willing => game.director.JobWillingness(Id, true, agendaFit);
    private Transform target;
    private Transform mark, facing;
    private TextMesh labelShadow, bubbleShadow;

    private void Start()
    {
        labelShadow = Shadow(label);
        bubbleShadow = Shadow(bubble);
    }

    private static TextMesh Shadow(TextMesh source)
    {
        var shadow = Instantiate(source, source.transform);
        shadow.transform.localPosition = new Vector3(.017f, -.018f, .01f);
        shadow.transform.localRotation = Quaternion.identity;
        shadow.color = new Color(.04f, .08f, .12f);
        shadow.GetComponent<Renderer>().sortingOrder = -1;
        return shadow;
    }
    private float until;
    private Vector3 retreat;
    private SocialTuning Social => game.director.Tuning;
    private RelationshipValues Feelings => game.director.Graph.TowardPlayer(Id);

    public void Assign() => Set(DayOneRules.Assignment(Willing));
    public void Follow()
    {
        mark = null;
        Set(Behavior == NpcBehavior.Follow ? NpcBehavior.Idle : NpcBehavior.Follow);
    }
    public void Stop()
    {
        mark = null;
        Set(NpcBehavior.Idle);
    }

    public void WalkTo(Transform destination, Transform lookAt)
    {
        Stop();
        mark = destination;
        facing = lookAt;
        Seek(mark.position, agent.radius);
    }

    public void HelpCarry()
    {
        mark = null;
        Set(NpcBehavior.Push);
    }

    public void Speak(string text)
    {
        bubble.text = Wrap(text);
        until = Time.time + game.Rules.SpeechSeconds;
    }

    public void Respond(NpcReply reply)
    {
        if (!game.Intro || !game.Intro.Choosing) Speak(reply.Response.dialogue);
        if (mark || game.Intro && game.job.Active) return;
        var action = reply.Response.action_type;
        var next = NpcBehaviorRules.FromActionType(action, Behavior, game.job.Active);
        if (action == null) return;
        target = game.Actor(reply.ActorId);
        Set(next);
    }

    private static string Wrap(string text)
    {
        var result = "";
        int column = 0;
        foreach (string word in (text ?? "").Split(' '))
        {
            if (column + word.Length > 32) { result += "\n"; column = 0; }
            result += word + " ";
            column += word.Length + 1;
        }
        return result.Trim();
    }

    private void Set(NpcBehavior next)
    {
        game.job.Release(this);
        WorkRate = 0;
        Behavior = next;
        if (agent.isOnNavMesh) agent.ResetPath();
        if (next == NpcBehavior.Avoid) retreat = Away(target, game.Rules.AvoidDistance);
    }

    private Vector3 Away(Transform from, float distance)
    {
        var direction = Vector3.ProjectOnPlane(transform.position - from.position, Vector3.up);
        return transform.position + (direction == Vector3.zero ? transform.forward : direction.normalized) * distance;
    }

    public void Knock(Transform from)
    {
        var end = Away(from, game.Rules.ShoveDistance);
        if (agent.Raycast(end, out var hit)) end = hit.position;
        if (NavMesh.SamplePosition(end, out var safe, agent.height, agent.areaMask)) agent.Warp(safe.position);
    }

    private void Seek(Vector3 goal, float stop)
    {
        agent.stoppingDistance = stop;
        if (NavMesh.SamplePosition(goal, out var hit, agent.height, agent.areaMask))
            agent.SetDestination(hit.position);
    }

    private void Face(Transform other)
    {
        var dir = Vector3.ProjectOnPlane(other.position - transform.position, Vector3.up);
        if (dir.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(dir);
    }

    private void Update()
    {
        if (!game.Running || !agent.isOnNavMesh) return;
        if (mark)
        {
            if (!agent.pathPending && agent.remainingDistance <= game.Intro.tuning.SeatTolerance)
            {
                Face(facing);
                if (!game.Intro.Seated) mark = null;
            }
            model.localRotation = Quaternion.identity;
            label.text = definition.displayName;
            return;
        }
        var player = game.player.transform;
        float distance = PerceptionService.Distance(transform, player);
        if (NpcBehaviorRules.ShouldKeepAway(Feelings, Behavior, Social)) Behavior = NpcBehavior.KeepAway;
        else if (Behavior == NpcBehavior.KeepAway) Stop();
        WorkRate = 0;
        string status = "";
        switch (Behavior)
        {
            case NpcBehavior.Idle:
                if (distance <= game.Rules.FaceRange) Face(player);
                if (game.job.Active && Willing == Willingness.Refuse) status = "  /  Refusing";
                break;
            case NpcBehavior.Follow:
                if (distance > Social.KeepAwayDistance) Seek(player.position, game.Rules.ShoveReach);
                status = "  /  Walking with you";
                break;
            case NpcBehavior.KeepAway:
                if (distance < Social.KeepAwayDistance)
                    Seek(Away(player, Social.KeepAwayDistance - distance + agent.radius), 0);
                else Face(player);
                break;
            case NpcBehavior.Avoid:
                Seek(retreat, agent.radius);
                if (!agent.pathPending && agent.remainingDistance <= agent.radius * 2) Stop();
                break;
            case NpcBehavior.Push:
                var point = game.job.Reserve(this);
                if (!point)
                {
                    if (PerceptionService.Distance(transform, game.job.transform) < game.Rules.KeepAwayFromCrate)
                        Seek(Away(game.job.transform, game.Rules.KeepAwayFromCrate), agent.radius);
                    else agent.ResetPath();
                    status = "  /  Waiting";
                    break;
                }
                Seek(point.position, agent.radius);
                if (PerceptionService.Distance(transform, point) > game.Rules.PushTolerance) break;
                Face(game.job.transform);
                var will = Willing;
                if (game.Intro) WorkRate = game.Intro.CarryRate(this);
                else if (NpcBehaviorRules.KeepsPushing(Feelings, will, game.senses.Watched(transform), Social))
                    WorkRate = NpcBehaviorRules.Effort(will, Social);
                status = WorkRate > 0 ? "  /  Pushing" : "  /  Slacking";
                break;
            case NpcBehavior.Shove:
                if (Vector3.Distance(transform.position, target.position) > game.Rules.ShoveReach ||
                    !game.senses.Clear(transform, target))
                {
                    Seek(target.position, agent.radius);
                    break;
                }
                Face(target);
                var victim = target.GetComponent<NpcBody>();
                string id = victim ? victim.Id : GameSession.Player;
                game.events.Post(SocialEventKind.Shove, Id, id);
                if (victim) victim.Knock(transform);
                else game.player.ApplyShove(transform.forward);
                Stop();
                break;
        }
        model.localRotation = Quaternion.Euler(WorkRate > 0 ? 22 : 0, 0, 0);
        label.text = definition.displayName + status;
    }

    private void LateUpdate()
    {
        labelShadow.text = label.text;
        bubbleShadow.text = bubble.text;
        bool visible = game.senses.Watched(transform);
        label.gameObject.SetActive(visible);
        bubble.gameObject.SetActive(visible && Time.time < until && game.senses.Heard(transform));
        label.transform.rotation = bubble.transform.rotation = game.view.transform.rotation;
    }
}
