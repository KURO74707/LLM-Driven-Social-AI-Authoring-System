using System.Collections.Generic;
using System.Linq;
using System.Text;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Prototype v1 (Dec 20): the short full run. Holds the run state for Day 1 (stash, quota, ledger, gossip, overheard
/// talks) and, when the Day 1 timer ends, runs the evening campfire, skips to Day 3 and plays the accusation, the vote,
/// the ending card and the fact receipt as an IMGUI overlay. Day 2, the ship and the boat push are skipped tonight.
/// Adds itself to the Day 1 GameSession (any GameSession without a Day 0 intro). Debug: F6 = end Day 1 now,
/// F7 = jump to the Day 3 accusation with a preset picker. Spec: specs/prototype-v1-tonight.md.
/// </summary>
public sealed class PrototypeRun : MonoBehaviour
{
    private enum Stage { Day, DayOver, Campfire, DayThree, Accuse, Vote, Ending, Receipt }

    public SupplyStash Stash { get; } = new SupplyStash();
    public DailyQuota Quota { get; } = new DailyQuota(food: 4, water: 4, materials: 1, firewood: 3);
    public RunLedger Ledger { get; } = new RunLedger();
    public GossipLog Gossip { get; } = new GossipLog();
    public OverheardLog Overheard { get; } = new OverheardLog();
    public int Day { get; private set; } = 1;

    private GameSession game;
    private readonly Dictionary<int, SocialEvent> submitted = new Dictionary<int, SocialEvent>();
    private readonly HashSet<string> milestones = new HashSet<string>();
    private BeatScheduler phone;
    private float sunsetTime;
    private readonly List<string> eveningMessages = new();
    private Stage stage = Stage.Day;
    private bool begun, wasRunning;

    // Evening
    private readonly List<string> evening = new List<string>();
    private readonly HashSet<string> fed = new HashSet<string>();
    private bool playerEats = true, served;

    // Day 3
    private readonly List<string> dayThree = new List<string>();
    private string accused;
    private readonly string[] caseLines = { "", "", "" };
    private readonly HashSet<string> shown = new HashSet<string>();
    private VoteResult vote;
    private EndingResult ending;
    private bool showPresets;
    private Vector2 scroll;

    private GUIStyle body, title, box;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Attach()
    {
        foreach (var session in FindObjectsByType<GameSession>())
            if (!session.GetComponent<DayZeroDirector>() && !session.GetComponent<PrototypeRun>())
                session.gameObject.AddComponent<PrototypeRun>();
    }

    private void Awake()
    {
        game = GetComponent<GameSession>();
        // CompanyApp already posts the live quota at start, ahead of the authored 30 s reminder.
        if (game.player.spots.Length > 0)
            phone = new BeatScheduler(IslandTalkContent.PhoneBeats(1).Where(b => b.Id != "d1_quota"));
    }

    private void OnEnable()
    {
        game.director.Submitted += OnSubmitted;
        game.director.Evaluated += OnEvaluated;
        game.inventory.Added += OnClue;
    }

    private void OnDisable()
    {
        game.director.Submitted -= OnSubmitted;
        game.director.Evaluated -= OnEvaluated;
        game.inventory.Added -= OnClue;
    }

    private SocialGraph Graph => game.director.Graph;
    private SocialTuning Tuning => game.director.Tuning;
    private string PlayerName => string.IsNullOrEmpty(game.PlayerName) ? "You" : game.PlayerName;
    private IEnumerable<string> NpcIds => Graph.Npcs.Select(n => n.Id);
    private string Name(string id) => id == null ? "nobody" : id == Graph.PlayerId ? PlayerName : Graph.TryGetNpc(id, out var n) ? n.DisplayName : id;

    /// <summary>Report a story milestone ("job_started", "job_done", IslandTalkContent.RopeFound). Each counts once.</summary>
    public bool Milestone(string id)
    {
        if (id == null || !milestones.Add(id)) return false;
        phone?.StepCompleted(id, game.Seconds);
        return true;
    }
    public bool Reached(string id) => milestones.Contains(id);

    private void OnSubmitted(SocialEvent e)
    {
        if (e != null) submitted[e.Sequence] = e;
    }

    private void OnEvaluated(DirectorResult result, IReadOnlyList<AppliedChange> changes)
    {
        if (result == null || !submitted.TryGetValue(result.Sequence, out var e)) return;
        Gossip.Record(e, changes, game.director.Graph.PlayerId);
        Ledger.RecordEvent(e, changes, game.director.Graph.PlayerId);
    }

    private void OnClue(ClueInfo clue)
    {
        Ledger.RecordClue(clue, TeamBuildingCast.PlayerId);
        if (stage == Stage.Day && clue.Id == Evidence.CutRope) Milestone(IslandTalkContent.RopeFound);
    }

    private void Update()
    {
        if (Graph == null) return;
        if (!begun && game.Running)
        {
            begun = true;
            Ledger.Begin(Graph, 1);
            Stash.NewDay();
            if (game.player.spots.Length > 0)
            {
                new DayOneTalks(game, this).Begin();
                var rope = game.player.spots.Single(s => s.Spot.ClueId == Evidence.CutRope);
                StartCoroutine(rope.FetchRope(game, this));
            }
        }

        var keys = Keyboard.current;
        if (keys != null && keys.f6Key.wasPressedThisFrame && stage == Stage.Day) EndDayOne();
        if (keys != null && keys.f7Key.wasPressedThisFrame && stage < Stage.Accuse)
        {
            if (!begun) { begun = true; Ledger.Begin(Graph, 1); }
            StartDayThree();
            showPresets = true;
        }

        if (stage == Stage.Day && wasRunning && !game.Running) EndDayOne();
        if (phone != null && begun && stage <= Stage.Campfire) TickPhone();
        wasRunning = game.Running;
    }

    private void TickPhone()
    {
        if (game.job.Active) Milestone(DayTwoContent.Milestones.JobStarted);
        // Completing the haul stops the tide clock immediately. Keep the delayed texts readable
        // on the sunset and campfire cards, without starting any more daytime reminders.
        float now = game.Seconds + (stage == Stage.Day ? 0 : Time.time - sunsetTime);
        foreach (var beat in phone.Due(now))
        {
            if (stage != Stage.Day && beat.AfterStep == null) continue;
            if (beat.Channel == BeatChannel.Notification)
            {
                game.app.Notify(beat.Text, defer: true);
                continue;
            }
            bool group = beat.Channel == BeatChannel.GroupChat;
            string thread = group ? ChatInbox.GroupId : ChatInbox.DmId(beat.SpeakerId);
            game.Inbox.Post(thread, beat.SpeakerId, beat.Text, true);
            if (stage != Stage.Day)
                eveningMessages.Add($"{(group ? "Team" : "DM")}  /  {Name(beat.SpeakerId)}: {beat.Text}");
        }
    }

    // ---------- Day 1 → evening ----------

    private void EndDayOne()
    {
        if (stage != Stage.Day) return;
        sunsetTime = Time.time;
        if (game.job.State.IsComplete) Milestone(DayTwoContent.Milestones.JobDone);
        if (game.Running)
        {
            // F6: end the day early. Stop the session's clock the blunt way.
            game.job.Finish();
            game.enabled = false;
        }
        foreach (var body in game.bodies) body.Stop();
        var missed = Quota.CheckAtSunset(Stash, Graph, Tuning);
        evening.Clear();
        evening.Add($"Sunset. Water {Stash.Count(Supply.Water)}/{Quota.Water} · Food {Stash.Count(Supply.Food)}/{Quota.Food} · " +
                    $"Firewood {Stash.Count(Supply.Firewood)}/{Quota.Firewood} · Materials {Stash.Count(Supply.Materials)}/{Quota.Materials}");
        if (missed.Count > 0)
            evening.Add("Missed today: " + string.Join(", ", missed) + ". The app posts a sad face. Everyone looks at the team lead.");
        else
            evening.Add("Every quota met. The app posts a thumbs-up.");
        stage = Stage.DayOver;
        Freeze(true);
    }

    private void StartCampfire()
    {
        stage = Stage.Campfire;
        var present = NpcIds.ToList();
        var fire = CampfireFuel.Light(Stash, Graph, present, Tuning);
        evening.Clear();
        evening.Add(fire.Lit ? "You light the fire. Three logs crackle." : "No fire tonight. Not enough firewood. Everyone sits hunched in the dark, colder and angrier.");
        fed.Clear();
        foreach (var id in present) fed.Add(id);
        served = false;
    }

    private void ServeDinner()
    {
        var present = NpcIds.ToList();
        int rations = Rationing.Rations(Stash);
        var chosen = fed.Take(rations).ToList();
        var results = Rationing.Serve(Graph, Stash, present, chosen, playerEats && rations > chosen.Count, Tuning);
        foreach (var r in results)
            evening.Add(r.Fed ? $"{Name(r.NpcId)} eats." : r.OnPurpose ? $"{Name(r.NpcId)} goes without, and knows you chose it." : $"{Name(r.NpcId)} goes without. There wasn't enough.");

        var opener = DayTwoContent.CampfireOpener(1);
        evening.Add($"{Name(opener.SpeakerId)}: \"{opener.Text}\"");

        var report = Campfire.RunEvening(Graph, present, Gossip, Tuning);
        foreach (var g in report.Gossip) evening.Add(Campfire.Describe(g, Graph, PlayerName));
        if (report.Gossip.Count == 0) evening.Add("Nobody brings up what you did today. Not yet.");
        foreach (var pair in report.TowardPlayer)
        {
            var (before, after) = pair.Value;
            evening.Add($"{Name(pair.Key)} toward you: {Values(before)} → {Values(after)}");
        }
        served = true;
    }

    // ---------- Day 3 ----------

    private void StartDayThree()
    {
        if (game.enabled && game.Running)
        {
            game.job.Finish();
            game.enabled = false;
            foreach (var b in game.bodies) b.Stop();
        }
        Day = 3;
        Ledger.Day = 3;
        stage = Stage.DayThree;
        Freeze(true);
        dayThree.Clear();
        foreach (var beat in DayThreeContent.MorningBeats())
            dayThree.Add(beat.SpeakerId == null ? beat.Text : $"{Name(beat.SpeakerId)}: \"{beat.Text}\"");
        dayThree.Add("(Prototype: Day 2 is skipped. The ship stops, the boat is already in the water.)");
    }

    private void StartAccusation()
    {
        ending = EndingResolver.BeforeVote(Graph, DayThreeContent.RivalId, Tuning);
        if (ending != null)
        {
            Ledger.RecordNpcAct(DayThreeContent.RivalId, ending.Ending == Ending.Mutiny ? "pushed off without a vote" : "took over the decision");
            stage = Stage.Ending;
            return;
        }
        accused = null;
        shown.Clear();
        for (int i = 0; i < caseLines.Length; i++) caseLines[i] = "";
        stage = Stage.Accuse;
    }

    private void CastVote()
    {
        foreach (var clueId in shown)
        {
            var clue = game.inventory.Get(clueId);
            foreach (var npc in NpcIds)
            {
                Graph.MarkEvidenceShown(npc, clueId);
                if (clue != null && clue.RevealsPlayerSecret) Graph.MarkKnowsPlayerSecret(npc);
            }
        }
        vote = VoteRules.Cast(Graph, accused, null, DayThreeContent.OwnSuspicion, Tuning);
        ending = EndingResolver.AfterVote(Graph, vote, DayThreeContent.CulpritId, Tuning);
        stage = Stage.Vote;
    }

    private void ApplyPreset(DayThreePreset preset)
    {
        var fresh = game.director.FreshGraph();
        game.director.UseGraph(fresh);
        preset.Apply(Graph, game.inventory, Evidence.All());
        Ledger.Begin(Graph, 3);
        showPresets = false;
        StartAccusation();
    }

    // ---------- UI ----------

    private void Freeze(bool on)
    {
        if (game.player) game.player.enabled = !on;
        if (on)
        {
            StopAllCoroutines();
            game.app.HideForEvening();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void Styles()
    {
        if (body != null) return;
        body = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 16, richText = true };
        body.normal.textColor = new Color(0.93f, 0.91f, 0.84f);
        title = new GUIStyle(body) { fontSize = 26, fontStyle = FontStyle.Bold };
        box = new GUIStyle(GUI.skin.box);
        var bg = new Texture2D(1, 1);
        bg.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.07f, 0.94f));
        bg.Apply();
        box.normal.background = bg;
    }

    private void OnGUI()
    {
        if (stage == Stage.Day || Graph == null) return;
        Styles();
        float w = Mathf.Min(860, Screen.width - 40), h = Screen.height - 60;
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2, 30, w, h), box);
        scroll = GUILayout.BeginScrollView(scroll);
        switch (stage)
        {
            case Stage.DayOver: DrawDayOver(); break;
            case Stage.Campfire: DrawCampfire(); break;
            case Stage.DayThree: DrawDayThree(); break;
            case Stage.Accuse: DrawAccuse(); break;
            case Stage.Vote: DrawVote(); break;
            case Stage.Ending: DrawEnding(); break;
            case Stage.Receipt: DrawReceipt(); break;
        }
        if (stage == Stage.DayOver || stage == Stage.Campfire) Lines(eveningMessages);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void Lines(IEnumerable<string> lines)
    {
        foreach (var line in lines) GUILayout.Label(line, body);
    }

    private bool Next(string label)
    {
        GUILayout.Space(12);
        bool clicked = GUILayout.Button(label, GUILayout.Height(36));
        if (clicked) scroll = Vector2.zero;
        return clicked;
    }

    private void DrawDayOver()
    {
        GUILayout.Label("Day 1 is over", title);
        Lines(evening);
        if (Next("Walk to the campfire")) StartCampfire();
    }

    private void DrawCampfire()
    {
        GUILayout.Label("Evening campfire", title);
        Lines(evening);
        if (!served)
        {
            int rations = Rationing.Rations(Stash);
            GUILayout.Space(8);
            GUILayout.Label($"Dinner: {rations} ration(s) (1 food + 1 water each). Who eats? You serve in this order until it runs out.", body);
            foreach (var id in NpcIds.ToList())
            {
                bool on = GUILayout.Toggle(fed.Contains(id), " Feed " + Name(id));
                if (on) fed.Add(id); else fed.Remove(id);
            }
            playerEats = GUILayout.Toggle(playerEats, " You eat too (if a ration is left)");
            if (Next("Serve dinner")) ServeDinner();
            return;
        }
        if (Next("Sleep (skip to Day 3)")) StartDayThree();
    }

    private void DrawDayThree()
    {
        GUILayout.Label("Day 3: the last morning", title);
        if (showPresets)
        {
            GUILayout.Label("Debug (F7): start from a preset, or keep the current run.", body);
            foreach (var p in DayThreeContent.Presets())
                if (GUILayout.Button($"{p.Preset.Label}  →  accusing Alex gives: {DayThreeContent.EndingTitle(p.ExpectedWhenAccusingCulprit)}")) ApplyPreset(p);
            GUILayout.Space(8);
        }
        Lines(dayThree);
        if (Next("Go to the boat")) StartAccusation();
    }

    private void DrawAccuse()
    {
        GUILayout.Label("Four seats. Five of you.", title);
        GUILayout.Label("Everyone looks at you. Who stays behind?", body);
        GUILayout.BeginHorizontal();
        foreach (var id in NpcIds.ToList())
            if (GUILayout.Toggle(accused == id, Name(id), GUI.skin.button, GUILayout.Height(32))) accused = id;
        GUILayout.EndHorizontal();
        if (accused != null) GUILayout.Label($"{Name(accused)}: \"{DayThreeContent.AccusedLine(accused)}\"", body);

        GUILayout.Space(8);
        GUILayout.Label("Make your case (3 short lines, optional):", body);
        for (int i = 0; i < caseLines.Length; i++) caseLines[i] = GUILayout.TextField(caseLines[i], 120);

        GUILayout.Space(8);
        GUILayout.Label(game.inventory.Clues.Count == 0 ? "You have no evidence to show." : "Show evidence to everyone:", body);
        foreach (var clue in game.inventory.Clues)
        {
            bool on = GUILayout.Toggle(shown.Contains(clue.Id), " " + clue.DisplayName + (clue.RevealsPlayerSecret ? "  (careful: it has your name on it)" : ""));
            if (on) shown.Add(clue.Id); else shown.Remove(clue.Id);
        }
        GUI.enabled = accused != null;
        if (Next("Call the vote")) CastVote();
        GUI.enabled = true;
    }

    private void DrawVote()
    {
        GUILayout.Label("The vote", title);
        GUILayout.Label($"You: \"{Name(accused)} stays.\"", body);
        foreach (var line in caseLines.Where(l => !string.IsNullOrWhiteSpace(l))) GUILayout.Label($"You: \"{line.Trim()}\"", body);
        foreach (var b in vote.Ballots)
        {
            string said = DayThreeContent.VoteLine(b.NpcId, b.Reason).Replace("[Target]", Name(b.ForId));
            GUILayout.Label($"{Name(b.NpcId)}: \"{said}\"  ({(b.ForId == null ? "abstains" : "votes " + Name(b.ForId))})", body);
        }
        GUILayout.Label("Tally: " + string.Join(" · ", vote.Tally.OrderByDescending(p => p.Value).Select(p => $"{Name(p.Key)} {p.Value}")), body);
        if (Next("See who stays")) stage = Stage.Ending;
    }

    private void DrawEnding()
    {
        GUILayout.Label(DayThreeContent.EndingTitle(ending.Ending), title);
        GUILayout.Label(DayThreeContent.EndingText(ending.Ending).Replace("[Stays]", Name(ending.StaysBehind)), body);
        if (Next("Read the fact receipt")) stage = Stage.Receipt;
    }

    private void DrawReceipt()
    {
        GUILayout.Label("Fact receipt", title);
        GUILayout.Label(Receipt(), body);
        if (Next("Quit")) Application.Quit();
    }

    private string Receipt()
    {
        var r = Ledger.BuildReceipt(Graph);
        var s = new StringBuilder();
        s.AppendLine($"<b>Ending: {DayThreeContent.EndingTitle(ending.Ending)}</b>. {Name(ending.StaysBehind)} stayed behind.\n");
        s.AppendLine("<b>What really happened</b>");
        s.AppendLine(DayThreeContent.WhatReallyHappened + "\n");
        s.AppendLine("<b>What you found</b>");
        s.AppendLine(r.CluesFound.Count == 0 ? "Nothing." : string.Join(", ", r.CluesFound.Select(c => c.Summary)));
        s.AppendLine();
        s.AppendLine("<b>What you did that mattered</b>");
        if (r.PlayerHighlights.Count == 0) s.AppendLine("Nothing anyone will remember.");
        foreach (var e in r.PlayerHighlights) s.AppendLine($"Day {e.Day}: you {e.Summary}");
        if (accused != null) s.AppendLine($"Day 3: you named {Name(accused)}" + (shown.Count > 0 ? " and showed " + string.Join(", ", shown.Select(id => game.inventory.Get(id)?.DisplayName ?? id)) : "") + ".");
        s.AppendLine();
        s.AppendLine("<b>Each of them</b>");
        foreach (var n in r.Npcs)
        {
            s.AppendLine($"<b>{Name(n.NpcId)}</b>: {Values(n.Start)} → {Values(n.End)}");
            if (n.BiggestInfluence != null) s.AppendLine($"   Biggest cause: Day {n.BiggestInfluence.Day}, you {n.BiggestInfluence.Summary}");
            foreach (var d in n.Did) s.AppendLine($"   Day {d.Day}: {d.Summary}");
            foreach (var t in n.Told) s.AppendLine($"   Told you: {t.Summary}");
            int brought = Stash.BroughtBy(n.NpcId, 1);
            s.AppendLine($"   Brought back {brought} supplies on Day 1.");
            if (vote != null)
            {
                var b = vote.Ballots.FirstOrDefault(x => x.NpcId == n.NpcId);
                if (b != null) s.AppendLine($"   Voted: {(b.ForId == null ? "nobody" : Name(b.ForId))} ({b.Reason})");
            }
        }
        s.AppendLine($"\nYou brought back {Stash.BroughtBy(TeamBuildingCast.PlayerId, 1)} supplies on Day 1.");
        return s.ToString();
    }

    private static string Values(RelationshipValues v) =>
        $"T{v.Trust:0} R{v.Respect:0} F{v.Fear:0} A{v.Anger:0}";
}
