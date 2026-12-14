using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// On-screen social graph and test console (IMGUI). Shows every NPC's Trust/Respect/Fear/Anger live, the
/// Director's last reasons, and lets you send 15-word lines or physical acts without building any UI.
/// Doubles as the debug overlay for the portfolio video. Toggle with F1.
/// </summary>
[RequireComponent(typeof(SocialDirector))]
public sealed class SocialSandboxPanel : MonoBehaviour
{
    [SerializeField] private bool visible = true;
    [SerializeField] private Key toggleKey = Key.F1;
    [SerializeField] private int maxLogLines = 14;

    private static readonly string[] EvidenceIds =
        { Evidence.CutRope, Evidence.GregsPhone, Evidence.Multitool, Evidence.IncidentReport, Evidence.SamsPhoto };

    private SocialDirector director;
    private string line = string.Empty;
    private string targetId;
    private string viewSubject;
    private int evidenceIndex;
    private readonly HashSet<string> witnesses = new HashSet<string>();
    private readonly List<string> log = new List<string>();
    private readonly Dictionary<(string, string), float> flash = new Dictionary<(string, string), float>();
    private Vector2 logScroll;

    private void Awake() => director = GetComponent<SocialDirector>();

    private void OnEnable()
    {
        director = GetComponent<SocialDirector>();
        director.Submitted += OnSubmitted;
        director.Evaluated += OnEvaluated;
        director.Replied += OnReplied;
        director.Failed += OnFailed;
    }

    private void OnDisable()
    {
        director.Submitted -= OnSubmitted;
        director.Evaluated -= OnEvaluated;
        director.Replied -= OnReplied;
        director.Failed -= OnFailed;
    }

    private void Start()
    {
        if (director.Graph == null) return;
        foreach (var npc in director.Graph.Npcs) witnesses.Add(npc.Id);
        viewSubject = director.Graph.PlayerId;
    }

    public bool ReadOnly { get; set; }
    public void Toggle() => visible = !visible;
    private void OnSubmitted(SocialEvent e) => Log($"#{e.Sequence} {e.Kind} • witnesses: {string.Join(", ", e.WitnessIds)}");

    private void Update()
    {
        if (ReadOnly) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame) visible = !visible;
    }

    private void OnEvaluated(DirectorResult result, IReadOnlyList<AppliedChange> changes)
    {
        foreach (var change in changes) flash[(change.ObserverId, change.SubjectId)] = Time.unscaledTime;
        foreach (var update in result.Updates)
            if (!string.IsNullOrEmpty(update.Reason)) Log($"<i>{Name(update.NpcId)} thinks: \"{update.Reason}\"</i>"
                + (update.HotButton != null ? $" <color=#ff8a65>[hot: {update.HotButton}]</color>" : "")
                + (update.RejectedHotButton != null ? $" <color=#9e9e9e>[hot rejected: {update.RejectedHotButton}]</color>" : ""));
    }

    private void OnReplied(NpcReply reply)
    {
        string lie = reply.AllowedFacts.Any(f => f.Kind == RevealKind.FearLie) ? " <color=#ffd54f>[fear lie available]</color>" : "";
        string blurt = reply.AllowedFacts.Any(f => f.Kind == RevealKind.Blurt) ? " <color=#ff8a65>[blurt]</color>" : "";
        Log($"<b>{reply.DisplayName}</b> ({reply.Response.action_type ?? "null"}): {reply.Response.dialogue}{lie}{blurt}");
    }

    private void OnFailed(string error) => Log($"<color=#ef5350>{error}</color>");

    private void Log(string entry)
    {
        log.Add(entry);
        if (log.Count > 200) log.RemoveAt(0);
        logScroll.y = float.MaxValue;
    }

    private string Name(string id) => id == null ? "group" : id == director.Graph.PlayerId ? director.PlayerName
        : director.Graph.TryGetNpc(id, out var npc) ? npc.DisplayName : id;

    private void OnGUI()
    {
        if (!visible || director == null || director.Graph == null) return;
        var graph = director.Graph;
        GUILayout.BeginArea(new Rect(10, 10, 560, Screen.height - 20), GUI.skin.box);
        var rich = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

        GUILayout.Label($"<b>Social graph</b>  (F1 to hide){(director.IsBusy ? "   <color=#ffd54f>thinking...</color>" : "")}", rich);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Feelings toward:", GUILayout.Width(110));
        foreach (var id in graph.ActorIds)
            if (GUILayout.Toggle(viewSubject == id, Name(id), GUI.skin.button)) viewSubject = id;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("", GUILayout.Width(110));
        foreach (var header in new[] { "Trust", "Respect", "Fear", "Anger", "Job" }) GUILayout.Label($"<b>{header}</b>", rich, GUILayout.Width(80));
        GUILayout.EndHorizontal();
        foreach (var npc in graph.Npcs)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(npc.DisplayName, GUILayout.Width(110));
            if (npc.Id == viewSubject) { GUILayout.Label("-", GUILayout.Width(80)); GUILayout.EndHorizontal(); continue; }
            var v = graph.Get(npc.Id, viewSubject);
            bool recent = flash.TryGetValue((npc.Id, viewSubject), out float at) && Time.unscaledTime - at < 2f;
            foreach (var value in new[] { v.Trust, v.Respect, v.Fear, v.Anger }) Bar(value, recent);
            string job = viewSubject == graph.PlayerId ? director.JobWillingness(npc.Id, true, director.AgendaFit?.Invoke(npc.Id) ?? 0).ToString() : "";
            GUILayout.Label(job, GUILayout.Width(80));
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(6);
        if (!ReadOnly) DrawTools(graph, rich);
        logScroll = GUILayout.BeginScrollView(logScroll);
        foreach (var entry in log.Skip(Mathf.Max(0, log.Count - maxLogLines * 4))) GUILayout.Label(entry, rich);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawTools(SocialGraph graph, GUIStyle rich)
    {
        GUILayout.Label("<b>Talk</b>", rich);
        GUILayout.BeginHorizontal();
        GUILayout.Label("To:", GUILayout.Width(30));
        if (GUILayout.Toggle(targetId == null, "Group", GUI.skin.button)) targetId = null;
        foreach (var npc in graph.Npcs)
            if (GUILayout.Toggle(targetId == npc.Id, npc.DisplayName, GUI.skin.button)) targetId = npc.Id;
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Within earshot:", GUILayout.Width(100));
        foreach (var npc in graph.Npcs)
        {
            bool on = GUILayout.Toggle(witnesses.Contains(npc.Id), npc.DisplayName);
            if (on) witnesses.Add(npc.Id); else witnesses.Remove(npc.Id);
        }
        GUILayout.EndHorizontal();

        int words = PlayerLine.CountWords(line);
        int max = director.Tuning.MaxWordsPerLine;
        GUILayout.BeginHorizontal();
        line = GUILayout.TextField(line, GUILayout.Width(430));
        GUILayout.Label(words > max ? $"<color=#ef5350>{words}/{max}</color>" : $"{words}/{max}", rich, GUILayout.Width(50));
        GUI.enabled = !director.IsBusy && PlayerLine.IsValid(line, max);
        if (GUILayout.Button("Say") || (GUI.enabled && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return))
        {
            Log($"<b>{director.PlayerName}</b>{(targetId != null ? " to " + Name(targetId) : "")}: {line}");
            director.SubmitPlayerLine(line, targetId, Earshot());
            line = string.Empty;
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        director.JobInProgress = GUILayout.Toggle(director.JobInProgress, "Job in progress (NPCs may push)");
        GUILayout.EndHorizontal();
        GUILayout.Label("<b>Act</b> (on the selected person)", rich);
        GUILayout.BeginHorizontal();
        GUI.enabled = !director.IsBusy;
        if (GUILayout.Button("Work alongside")) Act(SocialEventKind.WorkAlongside, "");
        if (GUILayout.Button("Lead from back")) Act(SocialEventKind.LeadFromBack, "");
        if (GUILayout.Button("Give food")) Act(SocialEventKind.Give, "your own food ration");
        if (GUILayout.Button("Shove")) Act(SocialEventKind.Shove, "");
        if (GUILayout.Button("Step between")) Act(SocialEventKind.StepBetween, "");
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        evidenceIndex = Mathf.Clamp(evidenceIndex, 0, EvidenceIds.Length - 1);
        if (GUILayout.Button("<", GUILayout.Width(24))) evidenceIndex = (evidenceIndex + EvidenceIds.Length - 1) % EvidenceIds.Length;
        GUILayout.Label(EvidenceIds[evidenceIndex], GUILayout.Width(150));
        if (GUILayout.Button(">", GUILayout.Width(24))) evidenceIndex = (evidenceIndex + 1) % EvidenceIds.Length;
        if (GUILayout.Button("Show evidence")) Act(SocialEventKind.ShowEvidence, "", EvidenceIds[evidenceIndex]);
        if (GUILayout.Button("Run evening"))
        {
            director.RunEvening(Earshot());
            Log("<i>Evening: fear turned into resentment; status spread opinions.</i>");
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
    }

    private IEnumerable<string> Earshot() => witnesses.ToList();

    private void Act(SocialEventKind kind, string content, string evidence = null)
    {
        var e = new SocialEvent(director.NextSequence(), kind, director.Graph.PlayerId, targetId, content, Earshot(), evidence);
        Log($"<b>{director.PlayerName}</b> {e.Describe()}");
        director.Submit(e);
    }

    private static void Bar(float value, bool recent)
    {
        var rect = GUILayoutUtility.GetRect(80, 18, GUILayout.Width(80));
        GUI.Box(rect, GUIContent.none);
        var fill = new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * Mathf.Clamp01(value / 100f), rect.height - 2);
        var previous = GUI.color;
        GUI.color = recent ? new Color(1f, 0.85f, 0.3f) : new Color(0.45f, 0.75f, 1f);
        GUI.DrawTexture(fill, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Label(rect, $" {value:0}");
    }
}
