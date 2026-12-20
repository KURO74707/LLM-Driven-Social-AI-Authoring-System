using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

public sealed class GameSession : MonoBehaviour
{
    public DayOneAsset day;
    public SocialDirector director;
    public SocialSandboxPanel debugPanel;
    public PerceptionService senses;
    public SocialEventQueue events;
    public PlayerController player;
    public NpcBody[] bodies;
    public CrateJob job;
    public EvidencePickup[] pickups;
    public CompanyApp app;
    public Camera view;
    [Tooltip("Apply the pixel/olive art pass (DayOneAsset.art). Off in the grey box so the prototype materials stay readable.")]
    public bool pixelArt = true;
    public DayZeroDirector Intro { get; private set; }
    public ChatInbox Inbox { get; private set; }
    public ProximityChatBox Chat { get; private set; }
    public readonly EvidenceInventory inventory = new();
    private readonly List<Rect> visibleLabels = new();
    public LineBudget Budget { get; private set; }
    public string PlayerName { get; private set; }
    public bool Running { get; private set; }
    public float Seconds { get; private set; }
    public float Left => Mathf.Max(0, director.Tuning.DayOneTideSeconds - Seconds);
    public IslandTuning Rules => day.tuning;
    public const string Player = TeamBuildingCast.PlayerId;
    public NpcBody Body(string id) => bodies.First(n => n.Id == id);
    public Transform Actor(string id) => id == Player ? player.transform : Body(id).transform;

    private void Awake()
    {
        Intro = GetComponent<DayZeroDirector>();
        Chat = gameObject.AddComponent<ProximityChatBox>();
        Inbox = new ChatInbox(Player, bodies.Select(b => b.Id));
        if (Intro) Intro.Initialize(this);
        else director.Situation = NpcPromptBuilder.AfterDeathSituation;
        Budget = new LineBudget(director.Tuning.DayOneLineBudget);
        debugPanel.ReadOnly = true;
        if (day.art && pixelArt) view.gameObject.AddComponent<IslandArt>().Initialize(day.art);
        director.ReplyWitnesses = id => senses.WitnessesOf(SocialEventKind.Dialogue, Actor(id), id);
        director.AgendaFit = id => Body(id).agendaFit;
        director.Replied += OnReply;
    }

    private void OnReply(NpcReply reply)
    {
        if (!Running) return;
        if (reply.EventKind == SocialEventKind.Text)
        {
            Inbox.Post(reply.ThreadId, reply.NpcId, reply.Response.dialogue, false);
            return;
        }
        var speaker = Body(reply.NpcId);
        // The player may have moved since the event that prompted the reply.
        var heard = Chat.Heard(speaker, Player, reply.Response.dialogue);
        speaker.Respond(reply, heard);
        if (Intro && Intro.Choosing && heard?.Kind == ChatLineKind.Spoken) app.DinnerReply(reply);
    }

    public void Begin(string input)
    {
        if (PlayerName != null || !DayOneRules.ValidName(input)) return;
        PlayerName = director.PlayerName = input.Trim();
        Running = true;
        app.Opening();
        if (Intro) Intro.Arrive();
    }

    private void LateUpdate()
    {
        if (Running) AdvanceDay();
        visibleLabels.Clear();
        foreach (var body in bodies) body.PlaceLabels(visibleLabels);
    }

    private void AdvanceDay()
    {
        float dt = Intro ? Time.deltaTime : Mathf.Min(Time.deltaTime, Left);
        Seconds += dt;
        job.Advance(dt);
        if (Intro)
        {
            Intro.Tick();
            if (Intro.Complete) Running = false;
            return;
        }
        if (!job.State.IsComplete && Left > 0) return;
        EndDayOne();
    }

    internal void EndDayOne()
    {
        if (!Running) return;
        Running = false;
        job.Finish();
        foreach (var body in bodies) body.Stop();
        app.End();
    }
}
