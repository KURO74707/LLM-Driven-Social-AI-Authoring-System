# Day 0: arrival and tutorial

**Owner:** Codex (implementation) · **Spec and review:** Claude · **Playtest:** Emily
**Branch:** `codex/day0-intro` from `claude/project-thread-kwdbm6` (PR #1 branch, which already holds Phase 2)
**Target:** done by 2026-12-19

## Goal

A 10-15 minute playable intro the evening everyone arrives. Greg is alive, nobody is a suspect yet, and every system the player needs on Day 1 is taught by doing it once: walking, looking, the company app, 15-word lines, pushing the crate together, catching a slacker, private DMs vs the public group chat, and reading people (the icebreaker). It also plants the mystery: Alex and Greg argue about "the audit", someone fiddles with the rope gear, and Greg texts "big news tomorrow".

When this is done Emily should be able to play Day 0 into Day 1 without being told any controls.

## Decisions this spec follows (Emily, Dec 14)

- **Light carry-over.** How NPCs feel about the player at the end of Day 0 carries into Day 1, capped at ±15 per value. Only feelings toward the player carry, never facts or clues, so Day 0 can never lock the mystery. The end-of-day card shows up to 3 notes such as "Morgan noticed you cut them off."
- **Greg is LLM-driven on rails.** Story beats are scripted text. Free chat with Greg goes through the normal Director with his fact sheet, which contains no layoff or audit information, so nothing he says can contradict Day 1.
- **Same camera and controls as Day 1** (over-the-shoulder, Input System only).
- **Talking out loud uses the bottom-left chat box** ([proximity-chat.md](proximity-chat.md), decided Dec 14). The phone is only for group chat, DMs, evidence and notes. Build the chat box on this branch before the `talk` step.

## Out of scope

Days 2-3, voice, art beyond blockout, audio, save/load, Jordan, skipping Day 0 from a menu (a debug skip key is enough).

## What already exists (don't rewrite)

All Day 0 rules and content are in Core with EditMode tests (`DayZeroCoreTests`). Build the Unity side on these. If something is missing, add it in Core with a test and list it under **Spec questions** in the PR.

| Need | Use |
| --- | --- |
| Cast incl. Greg, with Day 0 fact sheets | `DayZeroContent.Cast()`, `DayZeroContent.Greg` |
| Tutorial steps and on-screen hint | `DayZeroContent.Steps()`, `TutorialTracker` (`Report(PlayerAction)`, `Hint`, `Completed`, `IsComplete`, `Skip()`) |
| Scripted beats | `DayZeroContent.Beats()`, `BeatScheduler` (`StepCompleted(stepId, now)`, `Due(now)`) |
| Company app chats | `ChatInbox` (`GroupId`, `DmId(npc)`, `Post`, `ToEvent`, `Received`, `TotalUnread`), `ChatThread.Unread`/`MarkRead` |
| Icebreaker | `DayZeroContent.Icebreaker()`, `IcebreakerTurn.IsLie`, `GuessLine(index, npcName)` |
| Carry-over into Day 1 | `DayCarryOver.Snapshot`, `Apply`, `Notes`, `DefaultTemplates`; `SocialTuning.CarryOverCap/NoteThreshold/MaxNotes` |
| NPC prompt framing | `SocialDirector.Situation = NpcPromptBuilder.ArrivalSituation` on Day 0, `AfterDeathSituation` on Day 1 |
| Text messages | `SocialEventKind.Text`: witnesses are the chat members (from `ChatInbox.ToEvent`), not `PerceptionService`. Replies come back as `Text` with `NpcReply.EventKind == Text` and never carry an action. |
| Everything from Phase 2 | `GameSession`, `PlayerController`, `PerceptionService`, `SocialEventQueue`, `NpcBody`, `CrateJob`, `CompanyApp` |

`SocialDirector` now also retries one malformed NPC reply automatically; no Unity work needed for that.

## Deliverables

### 1. Scene: `Assets/TeamBuilding/Scenes/Island_Day0.unity`

Reuse the Day 1 island blockout (duplicate the scene or load it additively; your call, say which in the PR). Day 0 additions:

| Area | Contents | Why (level design) |
| --- | --- | --- |
| Dock (south-east) | Player and NPC spawn, the boat leaving | Arrival; first `walk` step leads the player up to camp |
| Beach camp | Tents not yet pitched, the supply crate *at the camp edge* (short 8-10 m carry, not the Day 1 tide job) | Teaches push without time pressure |
| Firepit | 6 seats in a ring | Dinner and icebreaker; everyone in earshot |
| Supply tent (edge of camp, dim) | Trust-fall rope gear in a crate | The `rope_gear_figure` cue happens here; Day 1 players remember the place |
| Player's tent | Sleep interact (E) | Ends the day |

Lighting: dusk at start, night after `dinner` (a directional light rotation or swapping skybox is enough).

### 2. `DayZeroDirector` (Runtime MonoBehaviour)

Owns the day. On start:

- Build the `SocialGraph` from `DayZeroContent.Cast()`. Greg needs an `NpcBody` and an `NpcDefinitionAsset` (generate assets from Core, see deliverable 7). Use the same starting values as Day 1 for the four.
- Set `director.Situation = NpcPromptBuilder.ArrivalSituation`.
- Take `dayStart = DayCarryOver.Snapshot(graph)`.
- Create `TutorialTracker(DayZeroContent.Steps())`, `BeatScheduler(DayZeroContent.Beats())`, `ChatInbox(GameSession.Player, cast ids incl. greg)`.
- Every frame: `foreach (var beat in beats.Due(time)) Play(beat)`. On `tracker.Completed`: `beats.StepCompleted(step.Id, time)`.

`Play(beat)` by channel:

| Channel | Do |
| --- | --- |
| `Say` | Speech bubble over the speaker (if on screen), and `log.Heard(...)` into the chat box log. Submit as a `Dialogue` event from the speaker with witnesses from `PerceptionService` (so NPCs can react to Greg). |
| `GroupChat` | `inbox.Post(ChatInbox.GroupId, speaker, text, scripted: true)`; notification toast. Do **not** submit scripted messages to the Director. |
| `DirectMessage` | `inbox.Post(ChatInbox.DmId(speaker), speaker, text, true)`; toast. |
| `Notification` | System toast only. |
| `Stage` | Call the stage cue (deliverable 5); show the text as an italic narration line. |

Replace `[Player]` in beat text with the player's name before showing it.

### 3. Tutorial hints and action reports

- A small hint panel (top-left) showing `tracker.Hint`; it fades between steps.
- Report each `PlayerAction` from where it happens:

| Action | When |
| --- | --- |
| `Moved` | Player moved 3 m from spawn |
| `LookedAround` | Camera yaw changed 90° total |
| `OpenedApp` | App opened (Tab) |
| `Talked` | Player line sent from the chat box as a `Dialogue` event (needs 2) |
| `Pushed` | Player is a crate contributor for 2 s |
| `NoticedSlacker` | During the crate step, one NPC (lowest willingness; Alex if tied) stops pushing when off screen. Report when the player puts them back on screen (`Perception.PlayerWatches`). Scripted, not a social rule. |
| `ReadDm` | Sam's DM thread opened |
| `RepliedDm` | Player sent a line in Sam's DM |
| `PostedInGroup` | Player sent a line in the group chat |
| `GuessedIcebreaker` | Player guessed one turn (needs 2) |
| `Slept` | E at the player's tent; only after `icebreaker` is done |

Reports for a step that isn't current are ignored by `TutorialTracker`, so report freely.
- F9 (debug): `tracker.Skip()`.

### 4. Company app: real chats

Extend `CompanyApp` (Phase 2) with a Chats tab backed by `ChatInbox`:

- Thread list: group "Team Offsite 2026" first, then one DM per NPC incl. Greg. Unread badge per thread and on the app icon (`TotalUnread`).
- Opening a thread calls `MarkRead()` and shows messages with sender names; scripted ones look the same as live ones.
- Input: same 15-word limit and `LineBudget` as the chat box. On send:
  1. `inbox.Post(threadId, Player, text, false)`
  2. `var e = inbox.ToEvent(seq, threadId, Player, text, addressedId)` (`addressedId` = an NPC picked from an optional "@" dropdown in the group; null otherwise)
  3. queue `e` in `SocialEventQueue` (the same one as spoken lines).
- NPC replies whose `EventKind == Text`: post them into the thread they answer (DM if the event was a DM, else group) with `scripted: false`. No speech bubble and no body action for text replies. They skip the earshot check that `GameSession.OnReply` applies to spoken replies (added in PR #3): a text arrives wherever the player is standing.
- Notification toasts for messages arriving while the app is closed.

### 5. Stage cues

Implement the three `StoryBeat.StageCue` values. Keep them as cheap animations or NavMesh moves; no cutscene camera.

| Cue | What happens |
| --- | --- |
| `move_to_dinner` | All NPCs walk to their firepit seat; light goes to night; hint shows "Join everyone at the fire." |
| `alex_greg_argue` | Alex and Greg walk 6-8 m from the fire and face each other. Each line goes through `ProximityChatLog.Heard`, so it is clear in earshot, muffled (`ProximityChat.Muffle`) a little further out, and missing beyond `MuffledRadius`; the player learns that distance matters. They return after ~8 s. |
| `rope_gear_figure` | A dark, unlabelled capsule crouches at the rope gear in the supply tent for ~6 s, then walks into the dark and despawns. It is never named; do not use any NPC's body or colour. |

### 6. Dinner icebreaker UI

After `move_to_dinner`, at the fire: a panel with one turn at a time from `DayZeroContent.Icebreaker()` (NPC name + 3 statements, shown as that NPC's speech bubbles in sequence).

- Player picks a statement (1/2/3 keys or click). Submit `GuessLine(index, name)` as a `Dialogue` event from the player to that NPC, witnesses from `PerceptionService`, so the Director scores it (calling Morgan a liar at dinner should sting).
- Show right/wrong after the reply. Player must guess at least 2 turns; the rest can be skipped with a "Pass" button.
- Greg's turn is always last.

### 7. Content assets and editor menu

- Extend `TeamBuildingCastMenu` with **Team Building > Generate Day 0 assets**: writes `Greg.asset` (NpcDefinitionAsset from `DayZeroContent.GregDefinition()`) and any Day 0 data assets you need. Content stays in Core; assets are generated, never hand-edited.
- Give Greg a distinct body colour (Hawaiian-shirt orange is fine).

### 8. End of day and hand-off to Day 1

When `Slept` completes:

1. Black screen "Day 0 complete" card.
2. Build the Day 1 graph exactly as Day 1 does today (from the Day 1 cast assets). Then `var applied = DayCarryOver.Apply(dayStart, day0Graph, day1Graph, tuning)`. Greg is not in Day 1, so his changes drop automatically.
3. Show `DayCarryOver.Notes(applied, day1Graph, DayCarryOver.DefaultTemplates, tuning)` lines on the card (0-3 lines; if none, show "Nobody's made up their mind about you yet.").
4. Load Day 1 with the carried graph and the player name, `director.Situation = NpcPromptBuilder.AfterDeathSituation`. The `LineBudget` resets.

Hand the graph and name across scenes with a small `DayHandoff` ScriptableObject or a static holder; Day 1 must still start standalone (no Day 0) with default values, for testing.

## Rules to keep

- No NPC ids, lines or thresholds in MonoBehaviours, except the scripted slacker pick and the stage-cue choreography. Text lives in `DayZeroContent`.
- Text events never go through `PerceptionService`. Spoken events always do.
- Scripted beats are never sent to the Director as player events.
- Input System only.
- Commit `.meta` files and the new scene.

## Acceptance (Emily's playtest)

1. Fresh start: name the character, land at the dock, and reach the end card without outside help, in 10-15 minutes.
2. Each hint appears once, in order, and disappears when done. F9 skips a stuck step.
3. Greg welcomes everyone out loud; the app installs; after opening it Greg names the player lead and Morgan reacts in the group.
4. Talking to two NPCs through the chat box (look + Enter) works with 15-word lines; a 16-word line is rejected.
5. Pushing the crate with one NPC moves it; one NPC slacks when off screen and goes back to work when the player looks at them.
6. Sam's DM arrives; replying gets a reply from Sam only, in the DM. Standing next to Morgan while DMing Sam doesn't make Morgan react.
7. A group message can make 2 people reply in the group chat; no physical actions follow a text.
8. Asking Greg about work, layoffs or "the audit" gets a deflection, never a confirmation.
9. Dinner: everyone walks to the fire, the icebreaker works, calling someone a liar can annoy them.
10. The Alex/Greg argument is readable up close and muffled from far away. The rope figure is unnamed.
11. Greg's night DM arrives; sleeping shows 0-3 carry-over notes, and Day 1 starts with those feelings (check in the F1 debug panel: no value moved more than 15 from its Day 1 default).
12. Day 1 still starts directly from its own scene.
13. All EditMode tests pass in Unity (Core: 63 at time of writing).

## PR checklist

- Top-down screenshot of the Day 0 blockout with the dock, camp, firepit and supply tent labelled.
- 60-90 s clip or GIF: lead pick, a DM exchange, the slacker, the argument.
- Under **Spec questions**: anything you changed or added in Core.
