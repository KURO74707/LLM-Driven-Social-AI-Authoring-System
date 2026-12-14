# Phase 2: Day 1 playable slice

**Owner:** Codex (implementation) · **Spec and review:** Claude · **Playtest:** Emily
**Branch:** `codex/phase-2-day1-slice` from `main` after PR #1 is merged
**Target:** done by 2026-12-21

## Goal

A player can play Day 1 start to finish in a real 3D scene: name their character, walk around the island, talk to the 4 core NPCs with 15-word lines through the company app, haul the supply crate before the tide (it needs 2 bodies, and the player can be one), find the cut rope and Greg's phone, show evidence to NPCs, and watch NPCs physically react (push, refuse, keep their distance, shove).

When this phase is done, Emily should be able to record a 60-second clip of a Day 1 run that shows respect vs fear working.

## Out of scope (Phase 3+)

Days 2 and 3, campfire debriefs, gossip while the player is away, the boat vote, endings, Jordan, art beyond blockout, audio, save/load.

## What already exists (don't rewrite)

Core logic is done and tested. Use these APIs; if one is missing something, add it in Core with a test and mention it under **Spec questions**.

| Need | Use |
| --- | --- |
| Feelings, facts, evidence shown | `SocialGraph` |
| Scoring an event, picking responders, NPC replies | `SocialDirector.Submit(SocialEvent)`, events `Evaluated`, `Replied`, `Failed`; `IsBusy` |
| Who witnesses an event | `Perception.Witnesses(observers, kind, actorId, tuning)` with `Observer(npcId, distance, hasLineOfSight)` |
| Crate job progress and leadership | `JobState.Tick(dt, contributors, "player")`, `TakeLeadershipReport(tuning)` |
| Clues | `Evidence.All()` (`ClueInfo`), `EvidenceInventory` |
| Body behavior | `NpcBehaviorRules.FromActionType`, `ShouldKeepAway`, `KeepsPushing`, `Effort`; `ActionPolicy.Allowed` |
| Job willingness | `SocialDirector.JobWillingness(npcId, watched, agendaFit)` |
| 15-word rule, line budget | `PlayerLine.IsValid`, `LineBudget` |
| Tuning | `SocialTuning` on `SocialDirector` (perception radii, tide time, line budget, thresholds) |

## Deliverables

### 1. Scene: `Assets/TeamBuilding/Scenes/Island_Day1.unity`

Greybox only (ProBuilder is not installed; use primitives). About 60 x 60 m. Bake a NavMesh.

| Area | Contents | Why (level design) |
| --- | --- | --- |
| Beach camp (center) | Spawn for player and 4 NPCs, tents, firepit | Social hub; everyone in earshot at the start |
| Shoreline (south, ~20 m from camp) | Supply crate (Rigidbody, ~200 kg) and Greg's bag with the phone (C2) next to it; a visible tide line that creeps up | The job; C2 is found *because* you go to the job |
| Path up to camp (~25 m, gentle slope) | Crate drop-off zone at the camp edge | Long enough that the player can't watch everyone the whole way |
| Cliff lookout (north, raised ~6 m, one ramp) | Anchor tree, the cut rope (C1) | Out of earshot of camp: a place to talk privately or snoop |
| Rocks behind the tents | A spot with no line of sight to camp | Private 1-on-1 conversations; physical acts here have no witnesses |

Add a top-down orthographic screenshot of the blockout to the PR (used later for the annotated portfolio map).

### 2. Player: `PlayerController` (Runtime)

- Third-person, WASD + mouse look, `CharacterController` or kinematic capsule. Input System actions asset `Assets/TeamBuilding/Input/TeamBuilding.inputactions` with actions Move, Look, Interact (E), Push (hold E near a push point), Shove (F, on the NPC in front within 1.5 m), App (Tab), Debug (F1).
- **Push:** while holding Push inside a crate push point trigger, the player counts as a contributor with effort 1.
- **Knockback:** `ApplyShove(Vector3 impulse)` stumbles the player ~1.5 m over 0.3 s.
- Player name comes from the start screen (deliverable 8).

### 3. Perception bridge: `PerceptionService` (Runtime)

- `IReadOnlyList<string> WitnessesOf(SocialEventKind kind, Transform actor, string actorId)`: builds `Observer`s for every NPC (distance on the XZ plane; line of sight = raycast from actor head to NPC head against an "Occluder" layer), then calls `Perception.Witnesses`.
- Every `SocialEvent` the game creates uses this for its witness list. Never hard-code witnesses.

### 4. NPC bodies: `NpcBody` (Runtime), one per NPC

- References its `NpcDefinitionAsset`, a `NavMeshAgent`, and a world-space speech bubble.
- Runs one `NpcBehavior` at a time:
  - **Idle:** stand, face the player if within 4 m.
  - **Push:** go to a free crate push point and push (contributor with effort `NpcBehaviorRules.Effort(willingness)`), as long as `KeepsPushing(...)` is true. `playerCanSeeThem` = player has line of sight within `SightRadius`. When it turns false, stand idle at the crate (visible slacking) and resume when it's true again.
  - **Avoid:** walk 6 m away from the event's actor, then Idle.
  - **Shove:** walk to the target, apply a shove (player: `ApplyShove`; NPC: NavMesh-safe knockback), then submit a `SocialEvent(Shove, actor = this NPC, target, witnesses = PerceptionService)` and return to Idle.
  - **KeepAway:** when `ShouldKeepAway` is true, keep at least `KeepAwayDistance` from the player (the fear tell).
- On `SocialDirector.Replied`: show the dialogue in the speech bubble for 4 s, and set behavior with `NpcBehaviorRules.FromActionType(reply.Response.action_type, current, jobActive)`.
- Animation is optional; a capsule with a facing indicator and a name label is fine.

### 5. Event queue: `SocialEventQueue` (Runtime)

`SocialDirector` rejects events while busy. Queue them instead: FIFO, max 4 (drop the oldest non-dialogue event when full, never a player line). Submit the next one when `IsBusy` turns false. All game code submits through the queue.

### 6. Crate job: `CrateJob` (Runtime)

- `JobState("day1_crate", requiredBodies: 2, secondsAtRequiredEffort: 90)`.
- 4 push points around the crate. Each frame, collect contributors (player + NPCs in Push who are actually at a point) and `Tick`. Move the crate along the path toward the drop-off at a speed proportional to progress gained (kinematic movement along a spline or waypoints is fine; don't fight physics).
- **Starting the job:** when the player first pushes the crate, or says a line while within 5 m of it, set `SocialDirector.JobInProgress = true`. Every NPC then gets an initial behavior from `JobWillingness(npcId, watched: true, agendaFit)`: Help or Reluctant → Push, Refuse → Idle. Agenda fit for this job: Sam +1, everyone else 0.
- **Leadership events:** call `TakeLeadershipReport(tuning)` every frame; when it returns a kind, submit `SocialEvent(kind, actor "player", target null, witnesses = PerceptionService)`. Also force one report when the job ends.
- **Tide:** a countdown of `DayOneTideSeconds`. If it runs out first, the crate is lost (sinks or floats away), Day 1 ends with "Crate lost", and every NPC who saw it gets a `LeadFromBack` event.
- Show progress and the tide timer on the HUD.

### 7. Evidence: `ClueDefinitionAsset`, `EvidencePickup`, inventory

- `ClueDefinitionAsset` (ScriptableObject) mirrors `ClueInfo` (id, display name, description, reveals player secret) with `ToClueInfo()`. Add an Editor menu that generates the 5 assets from `Evidence.All()` into `Assets/TeamBuilding/Data/Clues/`.
- `EvidencePickup` in the world: prompt "E: pick up", adds to a scene-wide `EvidenceInventory`, then disappears. Place C1 (rope at the anchor tree) and C2 (phone in Greg's bag). C3-C5 are not placed in Day 1.
- Picking up C2 adds a notification: "You're on the list too." (the player's secret).
- **Showing:** from the app's Evidence tab, pick a clue, then "Show to" lists NPCs within `HearingRadius`, plus "Everyone nearby". This submits `SocialEvent(ShowEvidence, "player", target, content: optional typed line, witnesses = PerceptionService, clue: clue.ToClueInfo())`.

### 8. Start screen and session

- Title card, then "What's your name?" (1-16 letters or spaces, trimmed). Store it in `GameSession` and set `SocialDirector` player name (add a setter). Default "Riley".
- Then the opening: the app shows Greg's last group-chat message with the player's name: *"[Name] is acting team lead until I'm back. Be nice. 👍"*.

### 9. Company app UI (uGUI)

Tab opens and closes the phone. The player can't move while it's open. Three tabs:

- **Chat:** transcript (player lines, NPC replies with names and colors), an input field with a live `n/15` counter that turns red over 15, recipient selector (NPCs in earshot, or "Everyone nearby"), and Send, which is disabled when the line is invalid, the line budget is spent, or the queue is full. Shows "Lines left today: n". On send: `LineBudget.TrySpend()`, then submit a `Dialogue` event to the queue. When the budget runs out: "No time to talk. The tide's coming in."
- **Evidence:** clue list with descriptions and Show to (see 7).
- **Notifications:** scripted pings from a `NotificationScheduleAsset` (time in seconds → text). Day 1 list:
  - 0 s: "Welcome to Team Offsite 2026! 🌴 Don't forget to hydrate."
  - 60 s: "Reminder: your quarterly self-assessment is due Friday."
  - 180 s: "⚠️ Tide alert for your location."
  - 300 s: "Congrats on 1 day without an incident! (Data may be delayed.)"

NPC thoughts are hidden in the app. The F1 `SocialSandboxPanel` still shows them for debugging.

### 10. End of Day 1

Ends when the crate reaches the drop-off or the tide timer runs out. Show a card: crate saved or lost, clues found, and for each NPC one line of body language from their values (e.g. "Sam won't meet your eyes." when Fear ≥ 60, "Morgan is quietly impressed." when Respect ≥ 65). Put the thresholds and lines in a ScriptableObject, not code. No ending logic yet.

## Acceptance

### Automated (EditMode, must pass)

Already present for Core: `PhaseTwoCoreTests` (perception, job, evidence, player secret, behavior rules) and all Phase 1 tests. Add tests for any new Core code. If you add pure logic to Runtime that could live in Core, move it to Core.

### Manual (run once in the Editor, tick in the PR)

LM Studio running, `LLMClient` Max Response Tokens ≈ 800.

1. Start, enter "Jo". Greg's pinned message says "Jo is acting team lead...".
2. At camp, open the app and type a 16-word line. Send is disabled and the counter is red. Trim to 15: it sends, the addressed NPC answers in a speech bubble, and "Lines left" drops by 1.
3. Walk behind the rocks with one NPC and talk. The F1 panel's log shows only that NPC as a witness.
4. Push the crate alone: it does not move. With one willing NPC pushing too, it moves and the progress bar fills.
5. Walk to the cliff while NPCs push. Within ~2 s, an NPC with low Respect and Trust stops pushing (visible at the crate). Come back into view: they resume.
6. Stay at the crate pushing for 45 s: the F1 log shows a `WorkAlongside` event and Respect rising. Stand back for 45 s instead: `LeadFromBack`.
7. Shove an NPC (F) in front of others. Witnesses' Fear rises, and NPCs over the fear threshold keep their distance from you afterwards.
8. Set Morgan's Start Anger to 90 in his asset, then taunt him about the trust fall. He may shove you (only if `ActionPolicy` allowed attack). He never shoves in response to a neutral question.
9. Pick up the rope and Greg's phone. Show the phone to Alex with Morgan nearby. Morgan's next reply can reference the player being on the layoff list, and Sam (out of earshot) cannot.
10. Let the tide timer run out: the crate is lost and the end card says so. In another run, deliver the crate: the end card shows saved and per-NPC lines.
11. Spend all 8 lines: Send is disabled with the tide message.
12. Zero errors in the Console during a full run (warnings from rejected LLM output are fine).

## PR checklist

- [ ] Branch `codex/phase-2-day1-slice`, PR into `main`, description per `AGENTS.md`
- [ ] All `.meta` files and the scene committed; no `Library/` or `UserSettings/`
- [ ] Input System only
- [ ] No hard-coded witness lists, NPC ids or thresholds in MonoBehaviours
- [ ] Top-down screenshot of the blockout and a short GIF of steps 4-5 in the PR
- [ ] Spec questions listed
