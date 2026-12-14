using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class DayZeroDirector : MonoBehaviour
{
    public DayZeroTuning tuning = new();
    public Transform boat, fire, tent, gear, exit, argumentLeft, argumentRight;
    public Transform[] seats, camp;
    public GameObject figure;
    public Light sun, firelight;

    private GameSession game;
    private SocialDirector Director => game.director;
    private readonly TutorialTracker tracker = new(DayZeroContent.Steps());
    private readonly BeatScheduler beats = new(DayZeroContent.Beats());
    private readonly HashSet<string> asked = new();
    private IReadOnlyDictionary<string, RelationshipValues> dayStart;
    private SocialGraph tomorrow;
    private Vector3 spawn;
    private float yaw, turned;
    private NpcBody helper;
    private bool slacking, dinner, finishedDinner;
    private PlayerAction? Step => tracker.Current?.Waits;
    public bool Complete => tracker.IsComplete;
    public bool Seated => dinner;
    public bool Choosing { get; private set; }
    public bool CanPush => !dinner && !game.job.State.IsComplete &&
        (game.job.Active || Step == PlayerAction.Pushed || Step == PlayerAction.NoticedSlacker);
    private bool WaitForLook => Step == PlayerAction.NoticedSlacker && !slacking;
    public bool PauseHaul => WaitForLook && game.job.State.Progress >= 1 - tuning.PushSeconds / tuning.HaulSeconds;
    public bool AskingAgain(string id) => Step == PlayerAction.Talked && asked.Contains(id);
    private bool CanSleep => Step == PlayerAction.Slept && beats.HasFired("greg_night");
    private string SamDm => ChatInbox.DmId(DayZeroContent.Sam);

    public void Initialize(GameSession session)
    {
        game = session;
        Director.UseGraph(Director.FreshGraph(DayZeroContent.Cast()));
        Director.Situation = NpcPromptBuilder.ArrivalSituation;
        Director.Scene = DayZeroContent.Arrival;
        dayStart = DayCarryOver.Snapshot(Director.Graph);
        tracker.Completed += Completed;
    }

    public void Arrive()
    {
        spawn = game.player.transform.position;
        yaw = game.player.transform.eulerAngles.y;
    }

    private void Completed(TutorialStep step)
    {
        beats.StepCompleted(step.Id, game.Seconds);
        if (step.Waits == PlayerAction.Moved)
            for (int i = 0; i < game.bodies.Length; i++)
                game.bodies[i].WalkTo(camp[i], game.player.transform);
        if (step.Waits == PlayerAction.GuessedIcebreaker)
        {
            finishedDinner = true;
            Choosing = false;
            game.app.HideTurns();
        }
        if (tracker.IsComplete) Sleep();
    }

    public void Opened() => tracker.Report(PlayerAction.OpenedApp);

    public void Read(string thread)
    {
        if (thread == SamDm && beats.HasFired("sam_dm")) tracker.Report(PlayerAction.ReadDm);
    }

    // Reserve enough of the shared budget to finish the mandatory conversations.
    public bool CanSpend(string thread, string target)
    {
        int needed = tracker.Remaining(PlayerAction.Talked) + tracker.Remaining(PlayerAction.RepliedDm)
            + tracker.Remaining(PlayerAction.PostedInGroup);
        return game.Budget.Remaining > needed || Advances(thread, target);
    }

    private bool Advances(string thread, string target) =>
        Step == PlayerAction.Talked && thread == null && target != null && !asked.Contains(target) ||
        Step == PlayerAction.RepliedDm && thread == SamDm ||
        Step == PlayerAction.PostedInGroup && thread == ChatInbox.GroupId && beats.HasFired("morgan_group");

    public void Sent(string thread, string target)
    {
        if (!Advances(thread, target)) return;
        if (thread == null) asked.Add(target);
        tracker.Report(Step.Value);
    }

    public void StartCarry()
    {
        Director.JobInProgress = true;
        foreach (var body in game.bodies) body.Stop();
        helper = game.bodies.OrderBy(n => SocialRules.WillingnessScore(Director.Graph.TowardPlayer(n.Id),
            true, n.agendaFit, Director.Tuning)).ThenByDescending(n => n.Id == "alex").First();
        helper.HelpCarry();
    }

    // Only the designated partner participates in this short two-person lesson.
    public float CarryRate(NpcBody body)
    {
        if (body != helper) return 0;
        if (Step == PlayerAction.NoticedSlacker)
        {
            if (!game.senses.Watched(body))
            {
                slacking = true;
                return 0;
            }
            if (slacking) tracker.Report(PlayerAction.NoticedSlacker);
        }
        return 1;
    }

    public void Tick()
    {
        if (Keyboard.current?.f9Key.wasPressedThisFrame == true) tracker.Skip();
        if (Complete) return;
        if (boat) boat.position += Vector3.back * (tuning.BoatSpeed * Time.deltaTime);
        var player = game.player.transform;
        if (Step == PlayerAction.Moved && Vector3.Distance(spawn, player.position) >= tuning.WalkMetres)
            tracker.Report(PlayerAction.Moved);
        float heading = player.eulerAngles.y;
        if (Step == PlayerAction.LookedAround)
        {
            turned += Mathf.Abs(Mathf.DeltaAngle(yaw, heading));
            if (turned >= tuning.LookDegrees) tracker.Report(PlayerAction.LookedAround);
        }
        yaw = heading;
        if (Step == PlayerAction.Pushed && game.job.State.PlayerPushSeconds >= tuning.PushSeconds &&
            game.job.State.EverContributed.Contains(helper.Id)) tracker.Report(PlayerAction.Pushed);
        foreach (var beat in beats.Due(game.Seconds)) Play(beat);
        if (Step == PlayerAction.GuessedIcebreaker && dinner && !Choosing && !game.app.IsOpen &&
            PerceptionService.Distance(player, fire) <= tuning.FireRadius &&
            game.bodies.All(b => game.senses.Heard(b.transform) && b.agent.remainingDistance <= tuning.SeatTolerance && !b.agent.pathPending))
            BeginTurns();
        game.app.Tutorial(Hint());
    }

    private string Hint()
    {
        if (WaitForLook) return DayZeroContent.LookAway;
        if (Step == PlayerAction.PostedInGroup && !beats.HasFired("morgan_group")) return DayZeroContent.WaitForGroup;
        if (Step == PlayerAction.GuessedIcebreaker && !Choosing)
            return dinner ? DayZeroContent.JoinFire : DayZeroContent.Unwind;
        if (Step == PlayerAction.Slept && !CanSleep) return DayZeroContent.Evening;
        return tracker.Hint;
    }

    private void Play(StoryBeat beat)
    {
        string text = beat.Text.Replace("[Player]", game.PlayerName);
        string id = beat.SpeakerId;
        switch (beat.Channel)
        {
            case BeatChannel.Say:
                game.Body(id).Speak(text);
                game.app.Spoken(id, text);
                game.events.Post(SocialEventKind.Dialogue, id, words: text);
                break;
            case BeatChannel.GroupChat:
                game.Inbox.Post(ChatInbox.GroupId, id, text, true);
                break;
            case BeatChannel.DirectMessage:
                game.Inbox.Post(ChatInbox.DmId(id), id, text, true);
                break;
            case BeatChannel.Notification:
                game.app.Notify(text);
                break;
            case BeatChannel.Stage:
                switch (beat.StageCue)
                {
                    case "move_to_dinner":
                        if (finishedDinner) break;
                        dinner = true;
                        if (game.job.Active) game.job.Finish();
                        Director.Scene = DayZeroContent.Dinner;
                        sun.transform.rotation = Quaternion.Euler(12, 145, 0);
                        sun.color = new Color(.46f, .58f, 1);
                        sun.intensity = .45f;
                        firelight.enabled = true;
                        RenderSettings.ambientLight = new Color(.24f, .28f, .43f);
                        RenderSettings.fogColor = game.view.backgroundColor = new Color(.07f, .11f, .19f);
                        for (int i = 0; i < game.bodies.Length; i++) game.bodies[i].WalkTo(seats[i], fire);
                        game.app.Narrate(text);
                        break;
                    case "alex_greg_argue": StartCoroutine(Argument(text)); break;
                    case "rope_gear_figure": StartCoroutine(Figure(text)); break;
                }
                break;
        }
    }

    private IEnumerator Argument(string text)
    {
        var alex = game.Body("alex");
        var greg = game.Body(DayZeroContent.Greg);
        alex.WalkTo(argumentLeft, greg.transform);
        greg.WalkTo(argumentRight, alex.transform);
        yield return null;
        yield return new WaitUntil(() => !alex.agent.pathPending && !greg.agent.pathPending &&
            alex.agent.remainingDistance <= tuning.SeatTolerance && greg.agent.remainingDistance <= tuning.SeatTolerance);
        for (float t = 0; t < tuning.ArgumentSeconds; t += Time.deltaTime)
        {
            game.app.Narrate(text, !game.senses.Heard(alex.transform));
            yield return null;
        }
        game.app.EndArgument();
        alex.WalkTo(seats[System.Array.IndexOf(game.bodies, alex)], fire);
        greg.WalkTo(seats[System.Array.IndexOf(game.bodies, greg)], fire);
    }

    private IEnumerator Figure(string text)
    {
        figure.transform.position = gear.position;
        figure.SetActive(true);
        bool seen = false;
        for (float t = 0; t < tuning.CrouchSeconds; t += Time.deltaTime)
        {
            if (!seen && game.senses.Watched(figure.transform, figure.transform.position + Vector3.up, out _))
            {
                seen = true;
                game.app.Narrate(text);
            }
            yield return null;
        }
        for (float t = 0; t < tuning.ExitSeconds; t += Time.deltaTime)
        {
            float f = t / tuning.ExitSeconds;
            figure.transform.position = Vector3.Lerp(gear.position, exit.position, f);
            figure.transform.localScale = new Vector3(1, 1 + Mathf.Min(f * 3, .6f), 1);
            yield return null;
        }
        Destroy(figure);
    }

    private readonly IReadOnlyList<IcebreakerTurn> turns = DayZeroContent.Icebreaker();
    private int turn, guesses;
    private bool ready;

    private void BeginTurns()
    {
        Choosing = true;
        StartCoroutine(Present());
    }

    private IEnumerator Present()
    {
        var current = turns[turn];
        var speaker = game.Body(current.NpcId);
        game.app.ShowTurn(speaker.definition.displayName, guesses >= tracker.Current.Count);
        for (int i = 0; i < current.Statements.Count; i++)
        {
            if (!Choosing) yield break;
            speaker.Speak(current.Statements[i]);
            game.app.Statement(i, current.Statements[i]);
            yield return new WaitForSeconds(tuning.StatementSeconds);
        }
        ready = Choosing;
        if (ready) game.app.EnableGuesses();
    }

    public void Guess(int index)
    {
        if (!Choosing || !ready || game.app.IsOpen) return;
        var current = turns[turn];
        string line = current.GuessLine(index, game.Body(current.NpcId).definition.displayName);
        bool right = current.IsLie(index);
        if (!game.events.Post(SocialEventKind.Dialogue, GameSession.Player, current.NpcId, line, guessCorrect: right)) return;
        ready = false;
        game.app.Spoken(GameSession.Player, line);
        StartCoroutine(Result(right));
    }

    private IEnumerator Result(bool right)
    {
        game.app.WaitForReply();
        yield return new WaitUntil(() => game.events.Idle);
        if (!Choosing) yield break;
        // Hold the final report until Pass or the last turn so the argument cannot interrupt dinner.
        if (++guesses < tracker.Current.Count) tracker.Report(PlayerAction.GuessedIcebreaker);
        game.app.ShowResult(right, turn == turns.Count - 1);
    }

    public void NextTurn(bool pass)
    {
        if (!Choosing) return;
        if (pass || ++turn == turns.Count)
        {
            if (guesses >= tracker.Current.Count) tracker.Report(PlayerAction.GuessedIcebreaker);
            return;
        }
        StartCoroutine(Present());
    }

    public bool AtTent(bool use)
    {
        if (!CanSleep || PerceptionService.Distance(game.player.transform, tent) > game.Rules.PickupRange) return false;
        game.app.Prompt(DayZeroContent.SleepPrompt);
        if (use) tracker.Report(PlayerAction.Slept);
        return true;
    }

    private void Sleep()
    {
        StopAllCoroutines();
        game.events.enabled = false;
        Director.Cancel();
        tomorrow = Director.FreshGraph();
        var applied = DayCarryOver.Apply(dayStart, Director.Graph, tomorrow, Director.Tuning);
        var notes = DayCarryOver.Notes(applied, tomorrow, DayCarryOver.DefaultTemplates, Director.Tuning);
        game.app.EndArrival(notes.Count == 0 ? DayZeroContent.NoNotes : string.Join("\n\n", notes.Select(n => n.Text)));
    }

    public void Continue()
    {
        DayHandoff.Send(tomorrow, game.PlayerName);
        SceneManager.LoadScene("Island_Day1");
    }
}

internal static class DayHandoff
{
    private static SocialGraph graph;
    private static string name;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Send(null, null);

    public static void Send(SocialGraph next, string player) => (graph, name) = (next, player);

    public static void Receive(GameSession game)
    {
        if (graph == null || game.Intro) return;
        game.director.UseGraph(graph);
        game.Begin(name);
        Reset();
    }
}
