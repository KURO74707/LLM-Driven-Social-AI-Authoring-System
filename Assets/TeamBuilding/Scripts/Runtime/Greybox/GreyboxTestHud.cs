using System.Linq;
using System.Text;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Level-test readout for the island grey box: what you'd hear at each overheard talk, which stand-in
/// would notice you, whether you're far enough from everyone for a pull-aside, and a stopwatch for walk times.
/// F3 hides the panel, F4 toggles the overlays (earshot rings and talk stand-ins), F5 starts/stops the stopwatch.
/// (F1, T and Enter belong to the game: debug panel and talking.)
/// </summary>
public sealed class GreyboxTestHud : MonoBehaviour
{
    [Tooltip("The player: the game's Lead (PlayerController) or the walk-only GreyboxWalker.")]
    public Transform player;
    [Tooltip("Earshot rings and talk stand-ins, toggled with F4.")]
    public GameObject overlays;

    [Header("From specs/survival-and-private-talk.md")]
    [Tooltip("CandorNoticeRadius: a speaker who can see you this close clams up.")]
    public float noticeRadius = 10f;
    [Tooltip("PrivateTalkMinDistance: a pull-aside needs everyone else at least this far away.")]
    public float privateDistance = 12f;

    [Header("Grey box assumption (spec question)")]
    [Tooltip("Stand-ins only notice you inside this view angle. The spec's sight check has no angle; set 360 to test that.")]
    public float viewAngle = 140f;
    [Tooltip("Where on the player the sight line aims (chest).")]
    public float targetHeight = 1.2f;

    private readonly SocialTuning tuning = new SocialTuning(); // HearingRadius 8, MuffledRadius 14
    private GreyboxStandIn[] standIns;
    private GreyboxTalkSpot[] talks;
    private int occluders;
    private bool showPanel = true;
    private float stopwatchStart = -1, lastLap = -1;
    private GUIStyle style;
    private GreyboxWalker walker;

    private void Start()
    {
        standIns = FindObjectsByType<GreyboxStandIn>(FindObjectsInactive.Include);
        talks = FindObjectsByType<GreyboxTalkSpot>().OrderBy(t => t.talkId).ToArray();
        occluders = LayerMask.GetMask("Occluder");
        if (player) walker = player.GetComponent<GreyboxWalker>();
        if (!walker && overlays) overlays.SetActive(false);
        showPanel = walker; // Gameplay has its own HUD. F3 still opens the level readout.
    }

    private void Update()
    {
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.f3Key.wasPressedThisFrame) showPanel = !showPanel;
        if (keys.f4Key.wasPressedThisFrame && overlays) overlays.SetActive(!overlays.activeSelf);
        if (keys.f5Key.wasPressedThisFrame)
        {
            if (stopwatchStart < 0) stopwatchStart = Time.time;
            else { lastLap = Time.time - stopwatchStart; stopwatchStart = -1; }
        }
    }

    public bool Notices(GreyboxStandIn npc, Vector3 target)
    {
        var toPlayer = target - npc.Eyes;
        if (toPlayer.magnitude > noticeRadius) return false;
        var flat = Vector3.ProjectOnPlane(toPlayer, Vector3.up);
        var forward = Vector3.ProjectOnPlane(npc.transform.forward, Vector3.up);
        if (viewAngle < 360 && Vector3.Angle(forward, flat) > viewAngle / 2) return false;
        return !Physics.Linecast(npc.Eyes, target, occluders, QueryTriggerInteraction.Ignore);
    }

    private void OnGUI()
    {
        if (!showPanel || !player) return;
        style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 15, richText = true, wordWrap = false };

        var p = player.position;
        bool sprinting = walker && walker.Sprinting;
        var target = p + Vector3.up * targetHeight;
        var text = new StringBuilder();
        text.AppendLine("<b>Island grey box</b>   F3 panel · F4 rings + stand-ins · F5 stopwatch");
        text.AppendLine($"Position  x {p.x:0}  z {p.z:0}  height {p.y:0.0} m");
        string watch = stopwatchStart >= 0 ? $"<color=#ffd75e>running {Time.time - stopwatchStart:0.0} s</color>"
            : lastLap >= 0 ? $"last {lastLap:0.0} s" : "press F5 to start";
        text.AppendLine($"Stopwatch  {watch}{(sprinting ? "  <color=#ff8a5e>(sprinting: not a fair time)</color>" : "")}");

        float nearest = standIns.Length == 0 ? float.PositiveInfinity
            : standIns.Min(s => Vector3.Distance(Flat(s.transform.position), Flat(p)));
        text.AppendLine(nearest >= privateDistance
            ? $"Pull-aside: <color=#b48cff>private here</color> (nearest stand-in {nearest:0} m)"
            : $"Pull-aside: not private (stand-in {nearest:0} m away, needs {privateDistance:0})");
        text.AppendLine();

        foreach (var talk in talks)
        {
            var speakers = standIns.Where(s => s.talkId == talk.talkId).ToList();
            if (speakers.Count == 0) continue;
            float d = speakers.Min(s => Vector3.Distance(s.Eyes, target));
            var heard = ProximityChat.Hears(d, tuning);
            string hear = heard == Audibility.Clear ? "<color=#7dff8a>clear</color>"
                : heard == Audibility.Muffled ? "<color=#ffd75e>muffled</color>" : "<color=#9a9a9a>nothing</color>";
            var seenBy = speakers.Where(s => Notices(s, target)).Select(s => s.npcName).ToList();
            string seen = seenBy.Count > 0 ? $"<color=#ff6a5e>SEEN by {string.Join(", ", seenBy)}</color>" : "unseen";
            text.AppendLine($"{talk.label,-28} {d,5:0.0} m   {hear}   {seen}");
        }

        var content = new GUIContent(text.ToString());
        var size = style.CalcSize(content);
        GUI.Box(new Rect(12, 12, size.x + 12, size.y + 8), content, style);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
}
