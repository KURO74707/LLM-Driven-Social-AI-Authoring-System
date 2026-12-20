using System.Collections.Generic;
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
    public Transform Head { get; private set; }
    public int agendaFit;
    public string Id => definition.id;
    public NpcBehavior Behavior { get; private set; }
    public float WorkRate { get; private set; }
    public Willingness Willing => game.director.JobWillingness(Id, true, agendaFit);
    private Transform target;
    private Transform mark, facing;
    private Transform partner;
    private Vector3 meetingPoint, returnPoint;
    public bool AtMeeting { get; private set; }
    public bool Meeting => partner;
    private UnityEngine.UI.Text caption;
    private string lastLabel, lastSpeech;

    private void Awake()
    {
        Head = model.Find("Head");
        // Phone replies use the authored label color. The overlay caption has its own tint.
        label.GetComponent<Renderer>().enabled = bubble.GetComponent<Renderer>().enabled = false;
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
        partner = null;
        AtMeeting = false;
        Set(NpcBehavior.Idle);
    }

    // Suspend ordinary movement, keeping Behavior intact so even a mid-talk crate assignment
    // takes effect when the speakers part. Never contribute to the job while away.
    public void Meet(Vector3 point, Transform other)
    {
        game.job.Release(this);
        WorkRate = 0;
        returnPoint = transform.position;
        partner = other;
        meetingPoint = point;
        Seek(point, agent.radius);
    }

    public void LeaveMeeting()
    {
        partner = null;
        AtMeeting = false;
        if (!agent.isOnNavMesh) return;
        agent.ResetPath();
        if (Behavior == NpcBehavior.Idle) Seek(returnPoint, agent.radius);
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

    public void Respond(NpcReply reply, ChatLine heard)
    {
        if (heard != null && (!game.Intro || !game.Intro.Choosing)) Speak(heard.Text);
        if (mark || Meeting || game.Intro && game.job.Active) return;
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
        if (!Meeting && agent.isOnNavMesh) agent.ResetPath();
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

    private float turnLeft;

    public void Address()
    {
        if (!mark && (Behavior == NpcBehavior.Idle || Behavior == NpcBehavior.Follow))
            turnLeft = game.Rules.ConversationTurnSeconds;
    }

    private void Update()
    {
        if (!game.Running || !agent.isOnNavMesh) return;
        if (Meeting)
        {
            AtMeeting = Vector3.Distance(transform.position, meetingPoint) <= game.Rules.PushTolerance;
            if (AtMeeting) Face(partner);
            else if (!agent.pathPending && !agent.hasPath) Seek(meetingPoint, agent.radius);
            model.localRotation = Quaternion.identity;
            label.text = definition.displayName;
            return;
        }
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
        bool turning = turnLeft > 0;
        if (turning)
        {
            var direction = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .001f && (Behavior == NpcBehavior.Idle || Behavior == NpcBehavior.Follow))
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime / turnLeft);
            turnLeft -= Time.deltaTime;
        }
        switch (Behavior)
        {
            case NpcBehavior.Idle:
                if (!turning && distance <= game.Rules.FaceRange) Face(player);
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
                else if (NpcBehaviorRules.KeepsPushing(Feelings, will, game.senses.Watched(this), Social))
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

    public void PlaceLabels(List<Rect> occupied)
    {
        if (!caption) caption = game.app.CreateCaption();
        var box = (RectTransform)caption.transform.parent;
        bool visible = game.senses.Watched(this);
        box.gameObject.SetActive(visible);
        if (!visible) return;
        bool thinking = game.Chat.Thinking == Id;
        if (thinking)
        {
            until = 0;
            int phase = Mathf.FloorToInt(Time.time / Mathf.Max(.01f, game.Rules.ConversationTurnSeconds)) % 3;
            bubble.text = phase == 0 ? "." : phase == 1 ? ".." : "...";
        }

        string speech = thinking || Time.time < until ? bubble.text : null;
        string title = label.text;
        if (lastLabel != title || lastSpeech != speech)
        {
            lastLabel = title;
            lastSpeech = speech;
            caption.text = string.IsNullOrEmpty(speech) ? lastLabel : lastLabel + "\n" + speech;
        }
        Vector2 canvas = ((RectTransform)box.parent).rect.size;
        float width = Mathf.Min(caption.preferredWidth + 20, Mathf.Min(canvas.x - 8, 380));
        if (box.sizeDelta.x != width) box.sizeDelta = new Vector2(width, box.sizeDelta.y);
        float height = caption.preferredHeight + 10;
        var point = game.view.WorldToViewportPoint(Head.position + Vector3.up * (Head.lossyScale.y * .5f + .11f));
        var rect = new Rect(Mathf.Clamp(point.x * canvas.x - width / 2, 4, canvas.x - width - 4),
            point.y * canvas.y, width, height);

        // Lift overlapping captions together with their speech, keeping the head's x.
        for (int i = 0; i < occupied.Count; i++)
        {
            if (!rect.Overlaps(occupied[i])) continue;
            rect.y = occupied[i].yMax + 4;
            i = -1;
        }
        // If the stack reaches the top, look for room below it instead.
        if (rect.yMax > canvas.y - 4)
        {
            rect.y = canvas.y - height - 4;
            for (int i = 0; i < occupied.Count; i++)
            {
                if (!rect.Overlaps(occupied[i])) continue;
                rect.y = occupied[i].yMin - height - 4;
                i = -1;
            }
        }
        rect.y = Mathf.Max(4, rect.y);
        occupied.Add(rect);
        box.sizeDelta = rect.size;
        box.anchoredPosition = rect.position;
    }
}
