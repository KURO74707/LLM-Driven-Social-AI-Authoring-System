using System;
using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

/// <summary>One NPC's reply to an event, after the Director picked them to respond.</summary>
public sealed class NpcReply
{
    public string ThreadId;
    public string ActorId;
    /// <summary>The kind of event being answered. A reply to a Text is itself a text in the same chat.</summary>
    public SocialEventKind EventKind;
    public string NpcId;
    public string DisplayName;
    public NPCResponse Response;
    public IReadOnlyList<FactReveal> AllowedFacts;
}

/// <summary>
/// Multi-NPC social Director. For each event it makes ONE batched LLM call that scores every witness's
/// Trust/Respect/Fear/Anger and picks up to two responders; code applies the deltas through the social
/// rules, gates which facts each responder may reveal, then asks each responder for one short reply.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class SocialDirector : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField] private LLMClient llm;
    [SerializeField] private NpcDefinitionAsset[] cast = Array.Empty<NpcDefinitionAsset>();
    [SerializeField] private string playerName = "Riley";
    [Tooltip("What is physically happening right now. NPCs only describe activities from this scene.")]
    [TextArea(2, 4)] [SerializeField] private string scene = NpcPromptBuilder.DefaultScene;
    [Tooltip("Who everyone is and what has happened, for NPC prompts. Day 0 uses NpcPromptBuilder.ArrivalSituation.")]
    [TextArea(2, 4)] [SerializeField] private string situation = NpcPromptBuilder.AfterDeathSituation;
    [Tooltip("A physical job is in progress, so NPCs may choose push.")]
    [SerializeField] private bool jobInProgress;

    [Header("Tuning")]
    [SerializeField] private SocialTuning tuning = new SocialTuning();
    [Tooltip("How many earlier events the Director and NPCs see as context.")]
    [Range(0, 20)] [SerializeField] private int historyLength = 8;
    [SerializeField] private bool debugLogs = true;

    public SocialGraph Graph { get; private set; }
    public SocialTuning Tuning => tuning;
    public string PlayerName { get => playerName; set => playerName = value; }
    public Func<string, IReadOnlyList<string>> ReplyWitnesses;
    public Func<string, int> AgendaFit;
    public event Action<SocialEvent> Submitted;
    public string Scene { get => scene; set => scene = value; }
    public string Situation { get => situation; set => situation = value; }
    private bool Arrival => situation == NpcPromptBuilder.ArrivalSituation;
    public bool JobInProgress { get => jobInProgress; set => jobInProgress = value; }
    public bool IsBusy { get; private set; }
    public string LastError { get; private set; }
    public DirectorResult LastResult { get; private set; }
    public IReadOnlyList<AppliedChange> LastChanges { get; private set; } = Array.Empty<AppliedChange>();
    public IReadOnlyList<SocialEvent> History => history;

    /// <summary>Fired after deltas are applied, before NPC replies are generated.</summary>
    public event Action<DirectorResult, IReadOnlyList<AppliedChange>> Evaluated;
    public event Action<NpcReply> Replied;
    public event Action<string> Failed;

    private readonly List<SocialEvent> history = new List<SocialEvent>();
    private int nextSequence = 1;
    private int requestVersion;

    private void Awake()
    {
        if (llm == null) llm = FindAnyObjectByType<LLMClient>();
        BuildGraph();
    }

    /// <summary>Rebuilds the social state from the cast assets, resetting all feelings.</summary>
    public SocialGraph FreshGraph(IEnumerable<NpcDefinition> definitions = null)
    {
        var assets = (cast ?? Array.Empty<NpcDefinitionAsset>()).Where(a => a != null).ToList();
        var graph = new SocialGraph(TeamBuildingCast.PlayerId, definitions ?? assets.Select(a => a.ToDefinition()));
        foreach (var asset in assets) graph.Set(asset.id, graph.PlayerId, asset.StartingFeelings);
        return graph;
    }

    public void BuildGraph() => UseGraph(FreshGraph());

    public void UseGraph(SocialGraph graph)
    {
        Graph = graph;
        history.Clear();
        nextSequence = 1;
    }

    public int NextSequence() => nextSequence++;

    /// <summary>Convenience for player dialogue. Returns false (and does nothing) if the line breaks the word limit.</summary>
    public bool SubmitPlayerLine(string text, string addressedNpcId, IEnumerable<string> witnessIds)
    {
        if (!PlayerLine.IsValid(text, tuning.MaxWordsPerLine)) return false;
        Submit(new SocialEvent(NextSequence(), SocialEventKind.Dialogue, Graph.PlayerId, addressedNpcId, text.Trim(), witnessIds));
        return true;
    }

    public void Submit(SocialEvent socialEvent)
    {
        if (socialEvent == null) return;
        if (IsBusy) { Fail("The Director is still evaluating the previous event."); return; }
        if (llm == null || !llm.isActiveAndEnabled) { Fail("No active LLMClient."); return; }
        Submitted?.Invoke(socialEvent);
        var witnesses = DirectorProtocol.ScoredWitnesses(Graph, socialEvent);
        if (witnesses.Count == 0)
        {
            Remember(socialEvent);
            return;
        }

        IsBusy = true;
        LastError = null;
        int version = ++requestVersion;
        // A batched prompt may only include history known to every scored witness.
        var shared = history.Where(h => witnesses.All(id => DayOneRules.KnowsEvent(h, id)));
        string payload = DirectorProtocol.BuildPayload(Graph, socialEvent, shared.TakeLast(historyLength));
        // SendRequest reports every failure, including a refused start, through the error callback.
        llm.SendRequest(payload, new[] { new ChatMessage("system", DirectorProtocol.BuildSystemPrompt(tuning, Arrival)) },
            raw => OnDirectorReply(version, socialEvent, raw), error => { if (version == requestVersion) Fail(error); },
            DirectorProtocol.ResponseFormat(Graph, socialEvent, tuning, Arrival), this);
    }

    private void OnDirectorReply(int version, SocialEvent socialEvent, string raw)
    {
        if (version != requestVersion || !IsBusy) return;
        if (llm.LastResponseHitTokenLimit) { Fail("The Director response was truncated. Raise Max Response Tokens on the LLMClient."); return; }
        if (!DirectorProtocol.TryParse(raw, Graph, socialEvent, tuning, out var result, out var error, Arrival))
        {
            Fail("Director response rejected: " + error + "\n" + raw);
            return;
        }

        LastResult = result;
        LastChanges = DirectorProtocol.Apply(Graph, socialEvent, result, tuning);
        Remember(socialEvent);
        if (debugLogs) LogChanges(socialEvent, result, LastChanges);
        Evaluated?.Invoke(result, LastChanges);

        var queue = new Queue<string>(result.Responders);
        RequestNextReply(version, socialEvent, result, queue);
    }

    private void RequestNextReply(int version, SocialEvent socialEvent, DirectorResult result, Queue<string> queue)
    {
        if (version != requestVersion) return;
        if (queue.Count == 0) { IsBusy = false; return; }
        string npcId = queue.Dequeue();
        var npc = Graph.GetNpc(npcId);
        string hot = result.Updates.FirstOrDefault(u => u.NpcId == npcId)?.HotButton;
        var allowed = FactGate.Evaluate(Graph, npcId, hot != null);
        var feelings = Graph.IsActor(socialEvent.ActorId) && socialEvent.ActorId != npcId ? Graph.Get(npcId, socialEvent.ActorId) : Graph.TowardPlayer(npcId);
        // Texting is not a physical act: a reply to a text can only keep the current behavior.
        IReadOnlyList<string> actions = socialEvent.Kind == SocialEventKind.Text
            ? Array.Empty<string>()
            : ActionPolicy.Allowed(feelings, socialEvent.Kind, hot != null, jobInProgress, tuning);
        Willingness? willingness = jobInProgress && socialEvent.Kind != SocialEventKind.Text ? JobWillingness(npcId, true, AgendaFit?.Invoke(npcId) ?? 0) : (Willingness?)null;
        string system = NpcPromptBuilder.Build(Graph, npcId, allowed, hot, willingness, playerName, scene, actions, situation);
        if (socialEvent.GuessCorrect.HasValue)
            system += socialEvent.GuessCorrect.Value
                ? "\nThe player caught the lie. React without adding details."
                : "\nThe quoted statement is TRUE. The player guessed wrong. React without adding details.";
        string user = Newtonsoft.Json.JsonConvert.SerializeObject(new
        {
            recent_history = history.Where(h => DayOneRules.KnowsEvent(h, npcId)).TakeLast(historyLength).Select(h => new
            {
                who = h.ActorId == Graph.PlayerId ? playerName : Graph.TryGetNpc(h.ActorId, out var a) ? a.DisplayName : h.ActorId,
                what = h.Describe()
            }),
            respond_to = socialEvent.Describe(),
            channel = socialEvent.Kind == SocialEventKind.Text
                ? "You are replying by text message on the company app. Write it like a text; action_type null."
                : "You are speaking out loud."
        });
        SendReply(version, socialEvent, result, queue, npcId, npc, allowed, actions, system, user, retried: false);
    }

    /// <summary>Asks one NPC for their reply. A malformed reply gets exactly one repair attempt with the parse error.</summary>
    private void SendReply(int version, SocialEvent socialEvent, DirectorResult result, Queue<string> queue, string npcId,
        NpcDefinition npc, IReadOnlyList<FactReveal> allowed, IReadOnlyList<string> actions, string system, string user, bool retried)
    {
        llm.SendRequest(user, new[] { new ChatMessage("system", system) }, raw =>
        {
            if (version != requestVersion) return;
            if (NPCResponse.TryParse(raw, true, out var response, out var parseError))
            {
                if (response.action_type != null && !actions.Contains(response.action_type))
                {
                    Debug.LogWarning($"[SOCIAL REPLY] {npc.DisplayName} chose '{response.action_type}', which doesn't fit this moment. Keeping current behavior.", this);
                    response = NPCResponse.TryParse(Newtonsoft.Json.JsonConvert.SerializeObject(new { action_type = (string)null, response.action, response.dialogue }),
                        true, out var coerced, out _) ? coerced : response;
                }
                if (Arrival)
                    response.dialogue = DayZeroContent.GuardReply(npcId, socialEvent.Content, response.dialogue);
                FactGate.Commit(Graph, npcId, allowed);
                bool texting = socialEvent.Kind == SocialEventKind.Text;
                var replyWitnesses = texting
                    ? socialEvent.WitnessIds.Where(id => id != npcId).Append(socialEvent.ActorId).Distinct()
                    : ReplyWitnesses?.Invoke(npcId) ?? socialEvent.WitnessIds.Where(id => id != npcId).Append(socialEvent.ActorId);
                var replyEvent = new SocialEvent(NextSequence(), texting ? SocialEventKind.Text : SocialEventKind.Dialogue,
                    npcId, null, response.dialogue, replyWitnesses, threadId: socialEvent.ThreadId);
                Remember(replyEvent);
                var reply = new NpcReply { ActorId = socialEvent.ActorId, EventKind = socialEvent.Kind, NpcId = npcId, DisplayName = npc.DisplayName, Response = response, AllowedFacts = allowed };
                reply.ThreadId = socialEvent.ThreadId;
                if (debugLogs) Debug.Log($"[SOCIAL REPLY] {npc.DisplayName} ({response.action_type ?? "null"}): {response.dialogue}\nAction: {response.action}", this);
                Replied?.Invoke(reply);
            }
            else if (!retried)
            {
                Debug.LogWarning($"[SOCIAL REPLY] {npc.DisplayName}'s reply was rejected ({parseError}). Asking once more.\n{raw}", this);
                string repair = user + "\n\nYour previous answer was invalid: " + parseError
                    + " Return ONLY the JSON object with action_type, action and dialogue.";
                SendReply(version, socialEvent, result, queue, npcId, npc, allowed, actions, system, repair, retried: true);
                return;
            }
            else Debug.LogWarning($"[SOCIAL REPLY] {npc.DisplayName}'s reply was rejected again: {parseError}\n{raw}", this);
            RequestNextReply(version, socialEvent, result, queue);
        }, error =>
        {
            if (version != requestVersion) return;
            Debug.LogWarning($"[SOCIAL REPLY] {npc.DisplayName}: {error}", this);
            RequestNextReply(version, socialEvent, result, queue);
        }, ReplyFormat(actions, DayZeroContent.GuessReactions(socialEvent, npcId)), this);
    }

    /// <summary>The reply schema with action_type limited to what <see cref="ActionPolicy"/> allows (plus null).</summary>
    private static Newtonsoft.Json.Linq.JObject ReplyFormat(IReadOnlyList<string> actions, IReadOnlyList<string> reactions)
    {
        var format = NPCResponse.ExecutionResponseFormat();
        var options = new Newtonsoft.Json.Linq.JArray();
        foreach (var action in actions) options.Add(action);
        options.Add(Newtonsoft.Json.Linq.JValue.CreateNull());
        format["json_schema"]["schema"]["properties"]["action_type"]["enum"] = options;
        if (reactions != null)
            format["json_schema"]["schema"]["properties"]["dialogue"]["enum"] = new Newtonsoft.Json.Linq.JArray(reactions);
        return format;
    }

    /// <summary>Campfire: fear turns into anger and higher-status opinions spread.</summary>
    public void RunEvening(IEnumerable<string> presentNpcIds)
    {
        SocialRules.ApplyEveningFearDecay(Graph, tuning);
        SocialRules.ApplyStatusSpread(Graph, presentNpcIds ?? Graph.Npcs.Select(n => n.Id), tuning);
    }

    public Willingness JobWillingness(string npcId, bool watched, int agendaFit) =>
        SocialRules.Classify(SocialRules.WillingnessScore(Graph.TowardPlayer(npcId), watched, agendaFit, tuning), tuning);

    public void Cancel()
    {
        if (!IsBusy) return;
        requestVersion++;
        IsBusy = false;
        if (llm != null) llm.CancelRequest(this);
    }

    private void Remember(SocialEvent socialEvent)
    {
        history.Add(socialEvent);
        int overflow = history.Count - Math.Max(historyLength * 4, 20);
        if (overflow > 0) history.RemoveRange(0, overflow);
    }

    private void Fail(string error)
    {
        IsBusy = false;
        LastError = error;
        Debug.LogWarning("[SOCIAL DIRECTOR] " + error, this);
        Failed?.Invoke(error);
    }

    private void LogChanges(SocialEvent socialEvent, DirectorResult result, IReadOnlyList<AppliedChange> changes)
    {
        var lines = new List<string> { $"[SOCIAL DIRECTOR] #{socialEvent.Sequence} {socialEvent.ActorId}: {socialEvent.Describe()}" };
        foreach (var update in result.Updates)
            lines.Add($"  {update.NpcId}: actor {update.TowardActor}, target {update.TowardTarget}, hot button {update.HotButton ?? "none"} - {update.Reason}");
        foreach (var change in changes)
            lines.Add($"  {change.ObserverId} -> {change.SubjectId}: {change.Before} => {change.After}");
        lines.Add("  Responders: " + (result.Responders.Count == 0 ? "none" : string.Join(", ", result.Responders)));
        Debug.Log(string.Join("\n", lines), this);
    }

    private void OnDisable() => Cancel();
}
