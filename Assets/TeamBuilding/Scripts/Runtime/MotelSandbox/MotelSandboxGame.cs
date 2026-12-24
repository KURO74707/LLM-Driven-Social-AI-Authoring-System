using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TeamBuilding.Social;
using TeamBuilding.Social.Sandbox;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace MotelSandbox
{
    /// <summary>
    /// Runs one motel evening: who hears what, the LLM queue (one request at a time), NPC intents from
    /// <see cref="SandboxRules"/>, the crate, the pour at sunset, the phone and the reset key.
    /// The UI lives in MotelSandboxGame.UI.cs. Rules and facts live in Core (TeamBuilding.Social.Sandbox).
    /// </summary>
    public sealed partial class MotelSandboxGame : MonoBehaviour
    {
        [Header("Scene")]
        public LLMClient llm;
        public MotelPlayer player;
        public MotelCrate crate;
        private MotelPitWalkway[] pitClutter;
        public MotelDuskCycle evening;
        public List<MotelNpc> npcs = new();
        [Tooltip("Grey slab that rises in the pit while Mae pours.")]
        public Transform pitFill;
        public Vector3 pitFillFrom, pitFillTo;

        [Header("Rules")]
        public SandboxTuning tuning = new();
        [Tooltip("Off = canned offline lines, no LM Studio needed.")]
        public bool useLLM = true;
        [Tooltip("Evening progress at which Mae starts pouring. The pour finishes at full night.")]
        [Range(0f, 1f)] public float pourStartsAt = .93f;
        [Min(1f)] public float pourSeconds = 30f;

        public SandboxState State { get; private set; }
        public bool LlmOnline { get; private set; } = true;
        public string LlmStatus { get; private set; } = "waiting";

        private sealed class Job
        {
            public string System, User, Label;
            public JObject Schema;
            public Action<string> Ok;
            public Action Fail;
            public int Priority;
        }

        private readonly List<Job> jobs = new();
        private bool inFlight;
        private float nextAmbient, nextIntentTick, nextBramGrumble, pourStarted = -1;
        private readonly Dictionary<string, float> argueReadyAt = new();
        private readonly Dictionary<string, float> sabotageHitAt = new();
        private readonly System.Random rng = new();
        private readonly Dictionary<string, IntentKind> grudge = new();

        private void Awake()
        {
            State = new SandboxState(tuning);
            nextAmbient = Time.time + 12f;
            foreach (var n in npcs) if (n) argueReadyAt[n.npcId] = 0;
        }

        private void Start()
        {
            Toast("Enter to talk   ·   Tab phone and notes   ·   E inspect", 8f);
            if (llm == null) { useLLM = false; LlmStatus = "no LLMClient: offline lines"; }
            StartCoroutine(CheckInIntro());
        }

        private MotelNpc Npc(string id) => npcs.FirstOrDefault(n => n && n.npcId == id);
        private Transform Body(string id) => id == MotelCast.Player ? player.transform : Npc(id)?.transform;

        private void Update()
        {
            float dt = Time.deltaTime;
            SandboxRules.Tick(State, dt);
            HandleKeys();
            UpdateIntents();
            UpdateCrate();
            UpdatePour();
            UpdateAmbient();
            UpdateCheckIn();
            UpdateApproaches();
            UpdateConversation();
            Pump();
        }

        // ------------------------------------------------------------------ keys

        private void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f9Key.wasPressedThisFrame) { ResetEvening(); return; }
            if (kb.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (player.PeekPose)
            {
                // Peeking through room 4's door gap: E, Esc or any move key steps back.
                if (Time.frameCount != openedFrame && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame ||
                    kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame))
                {
                    player.PeekPose = null;
                    player.InputLocked = false;
                }
                return;
            }
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (typing)
            {
                // Read in Update (not OnGUI): the text field swallows Enter before IMGUI events reach us.
                if (Time.frameCount == openedFrame) return;
                if (kb.escapeKey.wasPressedThisFrame) CloseChat();
                else if (enter)
                {
                    string text = draft;
                    CloseChat();
                    if (!string.IsNullOrWhiteSpace(text)) PlayerSays(text, shift);
                }
                return;
            }
            if (phoneOpen)
            {
                if (Time.frameCount == openedFrame) return;
                if (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) ClosePhone();
                else if (enter && phoneTab == 0 && phoneContact != null)
                {
                    if (!string.IsNullOrWhiteSpace(phoneDraft)) SendText(phoneContact, phoneDraft);
                    phoneDraft = "";
                }
                return;
            }
            if (enter) OpenChat();
            else if (kb.tabKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) OpenPhone();
            else if (kb.eKey.wasPressedThisFrame) Inspect();
        }

        private void ResetEvening()
        {
#if UNITY_EDITOR
            var scene = gameObject.scene;
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
#endif
        }

        // ------------------------------------------------------------------ talking

        /// <summary>The NPC the player is facing within <paramref name="radius"/>, or null.</summary>
        private MotelNpc Addressee(float radius)
        {
            // Keep talking to the same person while the conversation lasts, even if they drift off-centre.
            if (talkPartner && Vector3.Distance(talkPartner.transform.position, player.transform.position) <= radius) return talkPartner;
            var cam = player.view;
            MotelNpc best = null;
            float bestScore = float.MaxValue;
            foreach (var n in npcs)
            {
                if (!n) continue;
                float d = Vector3.Distance(n.transform.position, player.transform.position);
                if (d > radius) continue;
                var vp = cam.WorldToViewportPoint(n.transform.position + Vector3.up);
                float angle = Vector3.Angle(player.transform.forward, Flat(n.transform.position - player.transform.position));
                bool onScreen = vp.z > 0 && vp.x > .1f && vp.x < .9f;
                if (!onScreen && angle > 75f) continue;
                float score = Mathf.Abs(vp.x - .5f) * 4f + d * .15f + (onScreen ? 0 : 3f);
                if (score < bestScore) { bestScore = score; best = n; }
            }
            return best;
        }

        private List<MotelNpc> NpcsWithin(Vector3 p, float r, MotelNpc except = null)
            => npcs.Where(n => n && n != except && Vector3.Distance(n.transform.position, p) <= r).ToList();

        /// <summary>The player speaks out loud or whispers.</summary>
        private void PlayerSays(string text, bool whisper)
        {
            text = SandboxText.Clip(text, tuning.MaxLineChars);
            if (string.IsNullOrWhiteSpace(text)) return;
            var to = Addressee(whisper ? tuning.WhisperRadius : tuning.TalkRadius);
            if (whisper && to == null) { Toast("Get right next to someone to whisper.", 3f); return; }

            var hearers = whisper ? new List<MotelNpc>() : NpcsWithin(player.transform.position, tuning.TalkRadius, to);
            AddBubble(player.transform, "You", text, Audibility.Clear, whisper);
            AddLog("You", text, whisper ? "whisper" : null);

            string toName = to ? MotelCast.NameOf(to.npcId) : "everyone";
            foreach (var h in hearers) State.Mind(h.npcId).Remember($"Traveller to {toName}: \"{text}\"", tuning.MemoryLines);
            if (whisper)
                foreach (var w in NpcsWithin(player.transform.position, 10f, to))
                    State.Mind(w.npcId).Remember($"The traveller whispered something to {toName}.", tuning.MemoryLines);
            if (!to) return;

            SetTalkPartner(to);
            var juno = Npc(MotelCast.Juno);
            NoteTalkedTo(to.npcId, !whisper && juno && juno != to && Vector3.Distance(juno.transform.position, player.transform.position) <= tuning.TalkRadius);
            State.Mind(to.npcId).TalkedWithPlayer("Traveller", whisper ? $"(whispering) {text}" : text);
            thinking[to.npcId] = Time.time;
            var channel = whisper ? Channel.Whisper : Channel.Aloud;
            string id = to.npcId;
            Job job = null;
            job = new Job
            {
                Label = $"{MotelCast.NameOf(id)} replies",
                Priority = 2,
                System = SandboxPrompts.NpcSystem(State, id, to.Doing, Topic(id)),
                User = SandboxPrompts.PlayerLine(text, channel, hearers.Select(h => h.npcId)),
                Schema = SandboxPrompts.NpcSchema(),
                Ok = json => Answer(id, NpcVerdict.Parse(json), channel, job),
                Fail = () => Answer(id, SandboxFallback.Reply(State, id, text), channel),
            };
            Ask(job);
        }

        /// <summary>How many of an NPC's own last lines a reply may not repeat (Dec 23, Emily: 3 or 4 rounds).</summary>
        private const int NoRepeatWindow = 4;

        private void Answer(string id, NpcVerdict v, Channel channel, Job retry = null)
        {
            var mind = State.Mind(id);
            if (v != null && SandboxText.IsRepeat(v.Reply, mind.LastSaid(NoRepeatWindow)))
            {
                if (retry != null)
                {
                    // Ask once more, naming the line it repeated.
                    Ask(new Job
                    {
                        Label = retry.Label + " (rephrase)",
                        Priority = retry.Priority,
                        System = retry.System + $"\nYour first answer was \"{v.Reply}\", which repeats something you already said. " +
                                 "Say something different this time: a new detail, a question back, a dodge in new words, or change the subject.",
                        User = retry.User,
                        Schema = retry.Schema,
                        Ok = json => Answer(id, NpcVerdict.Parse(json), channel),
                        Fail = retry.Fail,
                    });
                    return;
                }
                // Still repeating: keep the model's scores, swap the words for a fresh offline line.
                v.Reply = SandboxFallback.Reply(State, id, "").Reply.Replace("(offline) ", "");
            }
            thinking.Remove(id);
            var outcome = SandboxRules.ApplyPlayerTurn(State, id, v, channel);
            mind.TalkedWithPlayer(MotelCast.NameOf(id), outcome.Reply);
            mind.Spoke(outcome.Reply);
            var npc = Npc(id);
            if (channel == Channel.Text)
            {
                AddText(id, false, outcome.Reply);
                if (npc) AddBubble(npc.transform, MotelCast.NameOf(id), "(types on phone)", Audibility.Clear, false, action: true);
            }
            else if (npc)
            {
                npc.HoldFor(player.transform, 5f);
                Speak(npc, outcome.Reply, channel == Channel.Whisper);
            }
            foreach (var secret in outcome.Revealed) Toast($"Secret found: {MotelCast.Secret(secret)?.Title}", 5f, true);
            if (outcome.GaveNumber) Toast($"{MotelCast.NameOf(id)} gave you their number (Tab)", 4f);
            OnPlayerTalkedTo(id);
        }

        /// <summary>An NPC says something out loud (or whispers). The player hears it by distance; NPCs remember it.</summary>
        private void Speak(MotelNpc npc, string text, bool whisper)
        {
            text = SandboxText.Clip(text, tuning.MaxLineChars);
            float d = Vector3.Distance(npc.transform.position, player.transform.position);
            Audibility a = whisper
                ? (d <= tuning.WhisperRadius * 1.5f ? Audibility.Clear : Audibility.None)
                : d <= tuning.TalkRadius ? Audibility.Clear : d <= tuning.MuffledRadius ? Audibility.Muffled : Audibility.None;
            string name = MotelCast.NameOf(npc.npcId);
            AddBubble(npc.transform, name, text, a, whisper);
            if (a == Audibility.Clear) AddLog(name, text, whisper ? "whisper" : null);
            else if (a == Audibility.Muffled) AddLog(name, ProximityChat.Muffle(text), "muffled");
            if (!whisper)
                foreach (var h in NpcsWithin(npc.transform.position, tuning.TalkRadius, npc))
                    State.Mind(h.npcId).Remember($"{name}: \"{text}\"", tuning.MemoryLines);
        }

        // ------------------------------------------------------------------ phone

        private void SendText(string id, string text)
        {
            text = SandboxText.Clip(text, tuning.MaxLineChars);
            if (string.IsNullOrWhiteSpace(text)) return;
            AddText(id, true, text);
            State.Mind(id).TalkedWithPlayer("Traveller (text)", text);
            NoteTalkedTo(id, false);
            var npc = Npc(id);
            if (npc) AddBubble(npc.transform, MotelCast.NameOf(id), "(checks phone)", Audibility.Clear, false, action: true);
            thinking[id] = Time.time;
            Job job = null;
            job = new Job
            {
                Label = $"{MotelCast.NameOf(id)} texts back",
                Priority = 1,
                System = SandboxPrompts.NpcSystem(State, id, npc ? npc.Doing : "around the motel", Topic(id)),
                User = SandboxPrompts.PlayerLine(text, Channel.Text, null),
                Schema = SandboxPrompts.NpcSchema(),
                Ok = json => Answer(id, NpcVerdict.Parse(json), Channel.Text, job),
                Fail = () => Answer(id, SandboxFallback.Reply(State, id, text), Channel.Text),
            };
            Ask(job);
        }

        // ------------------------------------------------------------------ NPC-to-NPC talk

        private void UpdateAmbient()
        {
            if (inFlight || jobs.Count > 0 || Time.time < nextAmbient) return;
            nextAmbient = Time.time + tuning.AmbientTalkInterval * Random.Range(.7f, 1.3f);
            var pairs = new List<(string, string)>();
            for (int i = 0; i < npcs.Count; i++)
            for (int j = i + 1; j < npcs.Count; j++)
            {
                var a = npcs[i]; var b = npcs[j];
                if (!a || !b || a.Busy || b.Busy) continue;
                if (Pushers >= 2 && (a.AtCrate || b.AtCrate)) continue;
                if (Vector3.Distance(a.transform.position, b.transform.position) <= 7f) pairs.Add((a.npcId, b.npcId));
            }
            var pick = SandboxRules.PickAmbientPair(State, pairs, rng);
            if (pick != null) Exchange(pick.Value.a, pick.Value.b, 0);
        }

        private void Exchange(string a, string b, int priority)
        {
            var na = Npc(a); var nb = Npc(b);
            if (!na || !nb) return;
            na.HoldFor(nb.transform, 10f);
            nb.HoldFor(na.transform, 10f);
            float tension = State.Mind(a).Anger(b) + State.Mind(b).Anger(a);
            Ask(new Job
            {
                Label = $"{MotelCast.NameOf(a)} and {MotelCast.NameOf(b)} talk",
                Priority = priority,
                System = SandboxPrompts.AmbientSystem(State, a, b, Topic(a, 1f)),
                User = SandboxPrompts.AmbientUser,
                Schema = SandboxPrompts.AmbientSchema(),
                Ok = json => StartCoroutine(PlayExchange(a, b, AmbientVerdict.Parse(json))),
                Fail = () => StartCoroutine(PlayExchange(a, b, SandboxFallback.Exchange(a, b, tension))),
            });
        }

        private IEnumerator PlayExchange(string a, string b, AmbientVerdict v)
        {
            SandboxRules.ApplyAmbient(State, a, b, v);
            var na = Npc(a); var nb = Npc(b);
            if (!na || !nb) yield break;
            na.HoldFor(nb.transform, 7f);
            nb.HoldFor(na.transform, 7f);
            Speak(na, v.LineA, v.Whisper);
            State.Mind(a).Spoke(v.LineA);
            yield return new WaitForSeconds(3.2f);
            Speak(nb, v.LineB, v.Whisper);
            State.Mind(b).Spoke(v.LineB);
        }

        // ------------------------------------------------------------------ intents

        private static readonly string[] ShoveLines = { "Back off!", "Get out of my face.", "Touch me again, I dare you.", "That's enough out of you." };
        private static readonly string[] KickLines = { "That thing isn't going anywhere.", "Let it sit there all night.", "Not tonight, Bram." };

        private void UpdateIntents()
        {
            if (Time.time >= nextIntentTick)
            {
                nextIntentTick = Time.time + .5f;
                foreach (var n in npcs)
                {
                    if (!n) continue;
                    var intent = SandboxRules.Decide(State, n.npcId);
                    if (n.npcId == MotelCast.Rook && intent.Kind == IntentKind.Help) intent = new Intent(IntentKind.Routine); // lazy
                    if (intent.Kind == IntentKind.Argue && Time.time < argueReadyAt.GetValueOrDefault(n.npcId)) intent = new Intent(IntentKind.Routine);
                    // Angry at the player: they don't follow you around. They snap at you when you come close.
                    grudge.Remove(n.npcId);
                    if (intent.Target == MotelCast.Player && (intent.Kind == IntentKind.Argue || intent.Kind == IntentKind.Shove))
                    {
                        grudge[n.npcId] = intent.Kind;
                        intent = new Intent(IntentKind.Routine);
                    }
                    n.SetIntent(intent, grudge.ContainsKey(n.npcId) ? "annoyed with you" : Describe(intent, n.npcId));
                }
            }

            AssignPushSlots();
            foreach (var n in npcs)
            {
                if (!n) continue;
                var target = n.Intent.Target != null ? Body(n.Intent.Target) : null;
                n.Tick(crate ? crate.PushSpot(pushSlot.GetValueOrDefault(n.npcId)) : n.transform.position,
                       crate ? crate.SabotageSpot : n.transform.position, target);
                if (grudge.TryGetValue(n.npcId, out var g) && !n.Busy && n.Near(player.transform.position, 2.2f))
                {
                    if (g == IntentKind.Shove && n.ReadyForAction(6f)) Shove(n, MotelCast.Player, player.transform);
                    else if (g == IntentKind.Argue && Time.time >= argueReadyAt.GetValueOrDefault(n.npcId) && !inFlight && jobs.Count == 0)
                    {
                        argueReadyAt[n.npcId] = Time.time + 25f;
                        ConfrontPlayer(n);
                        var gm = State.Mind(n.npcId);
                        gm.AngerAt[MotelCast.Player] = SandboxRules.Clamp100(gm.Anger(MotelCast.Player) - 8);
                    }
                }
                if (!target || n.Busy) continue;
                bool close = n.Near(target.position, 1.6f);
                if (n.Intent.Kind == IntentKind.Shove && close && n.ReadyForAction(3f)) Shove(n, n.Intent.Target, target);
                else if (n.Intent.Kind == IntentKind.Argue && close && !inFlight && jobs.Count == 0)
                {
                    argueReadyAt[n.npcId] = Time.time + 25f;
                    if (n.Intent.Target == MotelCast.Player) ConfrontPlayer(n);
                    else Exchange(n.npcId, n.Intent.Target, 1);
                    var m = State.Mind(n.npcId);
                    m.AngerAt[n.Intent.Target] = SandboxRules.Clamp100(m.Anger(n.Intent.Target) - 8);
                }
            }
        }

        private static readonly Dictionary<string, string[]> ConfrontLines = new()
        {
            [MotelCast.Rook] = new[] { "You keep asking about room 4, friend. Stop.", "Careful. Curious people have bad nights here.", "Find another motel if you don't like this one." },
            [MotelCast.Juno] = new[] { "Stay out of my business.", "Keep that up and you're sleeping in your car.", "I'm not your entertainment tonight." },
            [MotelCast.Mae] = new[] { "Either help or get off my site.", "You're in my way. Again.", "I don't have time for this." },
            [MotelCast.Bram] = new[] { "I don't like what you've been saying.", "Say it to my face, then.", "I work hard here. Back off." },
        };

        private void ConfrontPlayer(MotelNpc n)
        {
            n.HoldFor(player.transform, 6f);
            var lines = ConfrontLines.TryGetValue(n.npcId, out var l) ? l : ConfrontLines[MotelCast.Bram];
            var line = lines[Random.Range(0, lines.Length)];
            Speak(n, line, false);
            State.Mind(n.npcId).Spoke(line);
        }

        /// <summary>Something on the NPC's mind to mention, so replies don't circle the same topic.</summary>
        private string Topic(string id, float chance = .5f)
        {
            var c = MotelCast.Get(id);
            if (c == null || c.Smalltalk.Length == 0 || Random.value > chance) return null;
            return c.Smalltalk[Random.Range(0, c.Smalltalk.Length)];
        }

        private void Shove(MotelNpc n, string victim, Transform target)
        {
            var dir = Flat(target.position - n.transform.position).normalized;
            if (victim == MotelCast.Player) player.Knock(dir * 1.2f);
            else Npc(victim)?.Knock(dir * 1.2f);
            var witnesses = NpcsWithin(n.transform.position, 10f).Select(w => w.npcId).Where(w => w != n.npcId && w != victim);
            SandboxRules.ApplyShove(State, n.npcId, victim, witnesses);
            Speak(n, ShoveLines[Random.Range(0, ShoveLines.Length)], false);
            n.HoldFor(target, 2f);
        }

        private string Describe(Intent i, string id) => i.Kind switch
        {
            IntentKind.Help => id == MotelCast.Bram ? "pushing the crate" : "helping push the crate",
            IntentKind.Sabotage => "kicking the crate back",
            IntentKind.Argue => $"going to argue with {MotelCast.NameOf(i.Target)}",
            IntentKind.Shove => $"storming at {MotelCast.NameOf(i.Target)}",
            _ => id switch
            {
                MotelCast.Juno => checkIn == CheckIn.Waiting || checkIn == CheckIn.KeysKnown ? "looking for Otto's key ring" : "at the front desk",
                MotelCast.Rook => "hanging around by the vending machine and room 4",
                MotelCast.Mae => "getting the pit ready to pour",
                _ => "waiting by the crate",
            }
        };

        // ------------------------------------------------------------------ crate and pour

        public int Pushers { get; private set; }
        public int Saboteurs { get; private set; }

        private void UpdateCrate()
        {
            if (!crate || State.CrateInPit) return;
            Pushers = npcs.Count(n => n && n.Intent.Kind == IntentKind.Help && n.AtCrate && !n.Busy);
            if (player.HoldingInteract && Vector3.Distance(player.transform.position, crate.PushSpot(1)) <= 1.6f) Pushers++;
            var saboteurs = npcs.Where(n => n && n.Intent.Kind == IntentKind.Sabotage && n.AtCrate && !n.Busy).ToList();
            Saboteurs = saboteurs.Count;
            // Rocking must not re-block room 3 or restart Bram's hint timer. Sabotage still can (from Codex playtest).
            if (Saboteurs > 0) crate.RockingFloor = 0f;
            else if (crate.RockingFloor == 0f && crate.Moved >= tuning.DoorClearDistance) crate.RockingFloor = crate.Progress;
            if (Pushers != lastPushers) { lastPushers = Pushers; pushStartedAt = Time.time; }
            float pushTime = Time.time - pushStartedAt;
            bool shoving = SandboxRules.IsShoving(tuning, Pushers, pushTime);
            crate.Speed = State.CrateOpen ? 0 : SandboxRules.CrateSpeed(tuning, Pushers, Saboteurs, pushTime, crate.Moved);
            TireHelpers();
            State.CrateProgress = crate.Progress;
            CrateHints(shoving);

            foreach (var s in saboteurs)
            {
                if (Time.time < sabotageHitAt.GetValueOrDefault(s.npcId)) continue;
                sabotageHitAt[s.npcId] = Time.time + 5f;
                Speak(s, KickLines[Random.Range(0, KickLines.Length)], false);
                var m = State.Mind(s.npcId);
                m.AngerAt[MotelCast.Bram] = SandboxRules.Clamp100(m.Anger(MotelCast.Bram) - 12);
                if (SandboxRules.DamageCrate(State, s.npcId)) CrateOpened();
            }

            var bram = Npc(MotelCast.Bram);
            if (bram && Pushers == 1 && bram.AtCrate && Time.time >= nextBramGrumble)
            {
                nextBramGrumble = Time.time + 45f;
                Speak(bram, "Could use a hand here. It won't budge with one.", false);
            }

            // Mae drags the plank walkway off the pit just before the crate gets there.
            pitClutter ??= FindObjectsByType<MotelPitWalkway>();
            if (pitClutter.Length > 0 && !pitClutter[0].Cleared && (1f - crate.Progress) * crate.Length < 2.2f)
            {
                foreach (var w in pitClutter) w.Clear();
                State.Log("Mae cleared the pit");
                var mae = Npc(MotelCast.Mae);
                if (mae) Speak(mae, pitClutter.Length > 1 ? "Hold it! Let me get my plank and ladder out of there." : "Hold it! Let me get my plank out of the way.", false);
            }

            if (crate.Progress >= 1f)
            {
                crate.DropIntoPit();
                State.CrateInPit = true;
                Pushers = Saboteurs = 0;
                crate.Speed = 0;
                State.Log("The crate is in the pit");
                if (bram) Speak(bram, "Done. Now where's my two hundred, Rook?", false);
            }
        }

        private int lastPushers;
        private bool wasShoving, smelled;
        private float pushStartedAt, nextThud, nextBreath;

        /// <summary>The room 3 door is blocked until the crate has moved a little way off it.</summary>
        public bool DoorBlocked => crate && !State.CrateOpen && crate.Moved < tuning.DoorClearDistance;

        /// <summary>Little hints that something is wrong with the crate. Nothing says "body".</summary>
        private void CrateHints(bool shoving)
        {
            float d = Vector3.Distance(player.transform.position, crate.transform.position);
            if (!smelled && d <= 2.2f)
            {
                smelled = true;
                Toast("Something sweet and rotten hangs in the air by the crate.", 5f);
            }
            if (wasShoving && !shoving && Pushers > 0 && Pushers < 3)
            {
                // The crate rocks back down: something inside shifts.
                if (d <= 10f && Time.time >= nextThud)
                {
                    nextThud = Time.time + Random.Range(14f, 22f);
                    AddBubble(crate.transform, "Crate", "*thud*", Audibility.Clear, false, action: true);
                }
                var bram = Npc(MotelCast.Bram);
                if (bram && bram.AtCrate && Time.time >= nextBreath)
                {
                    nextBreath = Time.time + Random.Range(9f, 15f);
                    AddBubble(bram.transform, "Bram", Pushers == 1 ? "(leans on the crate, catching his breath)" : "(stops to breathe)", Audibility.Clear, false, action: true);
                }
            }
            wasShoving = shoving;
        }

        private void CrateOpened()
        {
            if (crate) crate.SplitOpen();
            Toast("The crate split open. Otto is inside.", 6f, true);
            StartCoroutine(Reactions());
        }

        private IEnumerator Reactions()
        {
            var lines = new Dictionary<string, string>
            {
                [MotelCast.Bram] = "Oh God. That's Otto.",
                [MotelCast.Juno] = "No. No, no, no.",
                [MotelCast.Rook] = "Everybody calm down. I can explain.",
                [MotelCast.Mae] = "I am not pouring over that.",
            };
            foreach (var kv in lines)
            {
                var n = Npc(kv.Key);
                if (!n) continue;
                if (crate) n.HoldFor(crate.transform, 4f);
                Speak(n, kv.Value, false);
                yield return new WaitForSeconds(1.6f);
            }
        }

        private void UpdatePour()
        {
            if (!evening || State.Poured) return;
            if (pourStarted < 0 && evening.progress >= pourStartsAt)
            {
                pourStarted = Time.time;
                evening.runClock = false;
                State.Log("Mae started pouring");
                var mae = Npc(MotelCast.Mae);
                if (State.CrateOpen) { if (mae) Speak(mae, "Nobody's pouring anything. Call someone.", false); }
                else if (State.CrateInPit) { if (mae) Speak(mae, "Pouring now. Stand back.", false); }
                else
                {
                    if (mae) Speak(mae, "Crate's not in. I'm pouring anyway, I'm done waiting.", false);
                    State.Mind(MotelCast.Rook).AngerAt[MotelCast.Bram] = SandboxRules.Clamp100(State.Mind(MotelCast.Rook).Anger(MotelCast.Bram) + 30);
                }
            }
            if (pourStarted < 0) return;
            float t = Mathf.Clamp01((Time.time - pourStarted) / pourSeconds);
            evening.progress = Mathf.Lerp(pourStartsAt, 1f, t);
            if (pitFill && !State.CrateOpen)
            {
                pitFill.gameObject.SetActive(true);
                pitFill.localPosition = Vector3.Lerp(pitFillFrom, pitFillTo, t);
            }
            if (t >= 1f)
            {
                State.Poured = true;
                evening.FinishPour();
                State.Log(State.CrateInPit && !State.CrateOpen ? "The pour is done. The crate is under the concrete." : "The pour is done. It's full night.");
            }
        }

        // ------------------------------------------------------------------ inspecting

        private MotelInspectable Focused()
        {
            MotelInspectable best = null;
            float bestScore = float.MaxValue;
            foreach (var i in FindObjectsByType<MotelInspectable>())
            {
                if (!i.isActiveAndEnabled) continue;
                var to = i.transform.position - player.transform.position;
                float d = Flat(to).magnitude;
                if (d > player.interactRange + .5f) continue;
                float angle = Vector3.Angle(player.transform.forward, Flat(to));
                if (angle > 70f) continue;
                float score = d + angle * .02f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private void Inspect()
        {
            var i = Focused();
            if (!i) return;
            if (i.clueId == "room3_door") { RoomDoor(); return; }
            if (i.clueId == "room4_door")
            {
                // Peek through the gap (Dec 24, Emily chose "Peek with E"): the camera moves up to the door.
                var peek = GameObject.Find("Room 4 peek");
                if (peek)
                {
                    player.PeekPose = peek.transform;
                    player.InputLocked = true;
                    openedFrame = Time.frameCount;
                    Toast("E to step back", 3f);
                }
            }
            var clue = MotelCast.Clue(i.clueId);
            bool isNew = SandboxRules.FindClue(State, i.clueId);
            if (clue != null) ShowClue(clue.Title, clue.Text, isNew);
            if (i.hideWhenFound) i.gameObject.SetActive(false);
            OnInspected(i.clueId);
        }

        // ------------------------------------------------------------------ LLM queue

        private void Ask(Job job)
        {
            jobs.Add(job);
            Pump();
        }

        private void Pump()
        {
            if (inFlight || jobs.Count == 0) return;
            var job = jobs.OrderByDescending(j => j.Priority).First();
            jobs.Remove(job);
            if (!useLLM || !llm)
            {
                LlmStatus = "offline lines";
                job.Fail();
                return;
            }
            inFlight = true;
            LlmStatus = job.Label + "…";
            bool done = false;
            var history = new[] { new ChatMessage("system", job.System) };
            bool started = llm.SendRequest(job.User, history,
                reply =>
                {
                    if (done) return;
                    done = true;
                    inFlight = false;
                    LlmOnline = true;
                    if (llm.LastResponseHitTokenLimit)
                    {
                        LlmStatus = "reply truncated: fallback line";
                        job.Fail();
                        return;
                    }
                    LlmStatus = "online";
                    try { job.Ok(reply); }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[MOTEL] Couldn't read the model reply ({e.Message}): {reply}");
                        job.Fail();
                    }
                },
                error =>
                {
                    if (done) return;
                    done = true;
                    inFlight = false;
                    LlmOnline = false;
                    LlmStatus = "offline: " + error;
                    Debug.LogWarning($"[MOTEL] LLM error, using an offline line: {error}");
                    job.Fail();
                },
                job.Schema, this);
            if (!started && !done)
            {
                done = true;
                inFlight = false;
                job.Fail();
            }
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
