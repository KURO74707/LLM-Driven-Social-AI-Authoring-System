# Face-to-face chat box (bottom left)

**Owner:** Codex (implementation) · **Spec and review:** Claude · **Playtest:** Emily
**Branch:** build it on `codex/day0-intro` before the Day 0 `talk` step if that branch is still open (Day 0 teaches talking, so don't build the tutorial on the old phone composer). Otherwise `codex/proximity-chat` from `claude/project-thread-kwdbm6`, after PR #3 (camera) merges.
**Needs:** PR #3 (over-the-shoulder camera, `Perception.PlayerWatches`, earshot check on replies).

## Goal

Decided by Emily (2026-12-14): talking out loud moves out of the phone into an FPS-style chat box in the bottom-left corner. **It should feel like talking to people face to face**: you look at someone, say a short line, and see them turn to you and answer over their head. The phone keeps everything that is *not* face to face: group chat, DMs, evidence and notes.

| Where | What |
| --- | --- |
| Chat box (bottom left) | Everything said out loud: your lines, NPC replies you can hear, muffled speech, Day 0 `Say` beats, icebreaker guesses, evidence you show in person |
| Phone (Tab, right side) | Group chat, DMs (`ChatInbox`), evidence inventory, notes, notifications |

## What already exists in Core (don't rewrite)

`Scripts/Core/ProximityChat.cs`, tested in `ProximityChatTests`:

| Need | Use |
| --- | --- |
| Who you're talking to | `ProximityChat.Addressee(listeners, aspect, tuning)`: the visible, in-earshot NPC nearest the screen centre (within `AddressAimRadius`), else `null` = everyone nearby |
| Who the box may name | `ProximityChat.VisibleListeners(...)`: on screen (`PlayerWatches`) and in earshot, nearest the centre first. Never list anyone else |
| Tab while typing | `ProximityChat.NextAddressee(visible, current)` |
| Hearing others | `ProximityChat.Hears(distance)`: `Clear` within `HearingRadius` (8 m), `Muffled` to `MuffledRadius` (14 m), else `None` |
| Transcript | `ProximityChatLog`: `Add`, `Heard(speaker, addressee, text, distance, now)` (muffles or drops by distance), `Recent(now)`, `Alpha(line, now)`, `Lines` |
| Numbers | `SocialTuning.MuffledRadius, AddressAimRadius, ChatLineSeconds, ChatFadeSeconds, ChatVisibleLines, ChatHistoryLines` |

Build each `Listener` from the camera: `viewport = camera.WorldToViewportPoint(npc head)`, `depth = viewport.z`, distance on the ground plane from the player, line of sight from the camera to the head (same as PR #3's `Watched`). `aspect = camera.aspect`.

## Layout

```
┌───────────────────────────────────────────────────────────┐
│ [hint, top-left]                         ┌──────────────┐ │
│                                          │   phone      │ │
│              Morgan: "Bold choice."      │   (Tab)      │ │
│                 [bubble over head]       │              │ │
│                      +                   └──────────────┘ │
│ Morgan  Bold choice, Greg.                                │
│ Riley → Morgan  Thanks. Help me with the crate?           │
│ Alex  (muffled) You … audit … until …                     │
│ ┌──────────────────────────────────────┐                  │
│ │ To Morgan ▸ |type here…        7/15  │                  │
│ └──────────────────────────────────────┘                  │
│  Heard by Morgan, Sam      Lines left 6                   │
└───────────────────────────────────────────────────────────┘
```

- Anchored bottom-left, about 34% of screen width, log height up to `ChatVisibleLines` lines. Sits above the key hints, never under the phone.
- A small crosshair dot at screen centre (the aim point for addressing). Only shown while the chat box is open, so it doesn't feel like a shooter.
- Log line format: **Name** in the speaker's body colour (`label.color`), then the text. Your own lines: **You → Morgan** (or **You** when talking to everyone). Muffled lines: grey italic, prefixed `(muffled)`. Narration: italic, no name. System lines: small, dim.
- Each line shows as one entry; long lines wrap.

## Behaviour

### Closed (default)

- Shows `log.Recent(now)` with each line's alpha from `log.Alpha(line, now)`. No background panel when closed, just text with a shadow, like an FPS kill feed.
- Nothing else on screen.

### Open: Enter (also T)

- Opens the input field and focuses it. Enter only works when the phone is closed and the game is running; opening the phone (Tab) while typing closes the box and keeps the draft.
- **Movement stops** (WASD types into the field). **Mouse look stays on and the cursor stays locked**, so you can turn to face whoever you want to talk to while typing. Interact, push and shove keys do nothing while the box is open.
- Log shows the full `log.Lines` history on a translucent panel; mouse wheel scrolls; it snaps to the newest line when a line arrives.
- Above the field: **To Morgan ▸** (or **To everyone nearby ▸**). Each frame, update it from `ProximityChat.Addressee(...)`. Tab overrides the aim with `NextAddressee` until the box closes or that person leaves `VisibleListeners`.
- Below the field: **Heard by** + display names from `VisibleListeners` (or "Nobody you can see is close enough to hear you."), word counter `n/15` (red over the limit), and `Lines left` from `LineBudget`. Hidden listeners are never named or counted: someone behind you still hears you and may gossip about it, and you shouldn't know.
- **Enter** sends, if `DayOneRules.CanSend(...)` passes and the queue isn't full, then closes the box. **Esc** closes without sending (keeps the draft).

### Sending a line (same rules as today's phone composer)

1. `Budget.TrySpend()`; start the crate job if within `JobStartRange` (move this from `CompanyApp.Send`).
2. `events.Post(SocialEventKind.Dialogue, Player, addressee, text)`. Witnesses still come from `PerceptionService` (earshot, not sight), unchanged.
3. `log.Add(ChatLineKind.Player, Player, addressee, text, Time.time)`.
4. Show the line as a speech bubble over the player for `SpeechSeconds`.
5. Report `PlayerAction.Talked` (Day 0).

### Face to face

These make it feel like a conversation rather than a text box:

- **They turn to you.** When the box opens with an addressee, and again when you send, the addressee turns to face the player over ~0.3 s, if they are `Idle` or `Follow`. Workers keep pushing; just turn the head/body label toward you if it's cheap, otherwise skip.
- **They think out loud.** While the Director is busy with a line addressed to someone, show an animated "…" bubble over them (only if on screen, per PR #3). Replace it with the reply.
- **They answer over their head.** NPC replies keep the existing bubble (`NpcBody.Respond`), and the line goes to the log through `log.Heard(npc, Player, text, distance, Time.time)`. This replaces the earshot check PR #3 added in `GameSession.OnReply`: clear in earshot, muffled a bit further, dropped beyond that. Replies from NPCs behind you still go in the log when you can hear them (hearing doesn't need sight) but their bubble stays hidden.
- No camera lock or zoom; the player keeps control of the camera.

### Other spoken things that go in the log

| Source | Log call |
| --- | --- |
| Day 0 `Say` beats | `log.Heard(speaker, null, text, distance, now)` + bubble (bubble only if on screen) |
| `alex_greg_argue` cue | `log.Heard(...)` per line; this gives the "muffled from far away" effect the Day 0 spec asks for |
| `Stage` beats | `log.Add(Narration, null, null, text, now)` |
| Icebreaker guess (Day 0) | The panel stays; the `GuessLine` text also goes in the log as a `Player` line and as a bubble |
| Showing evidence in person | Started from the phone's Evidence page (stays there). Its "Show to" picker lists only `VisibleListeners`. Log: `Player` line "[Greg's phone] your words" |
| Errors | `System` lines: "No lines left today.", "Too many words (17/15).", "Connection interrupted." |

Text replies (`NpcReply.EventKind == Text`) never go to this log or a bubble; they go to the phone thread they answer.

## Changes to existing code

- **`CompanyApp`:** remove the "To / Everyone nearby" composer and the nearby talk feed from the Chats page; that page becomes the `ChatInbox` thread list from the Day 0 spec (Day 1 uses it too). `CompanyApp.Reply` for spoken replies goes away. Keep Evidence and Alerts pages. Key hints bar: `WASD Move   Enter Talk   Tab Phone   F1 Graph`.
- **Day 1 opening:** don't auto-open the phone at start any more; show the pinned Greg message as a notification toast instead, so the first thing the player sees is the island.
- **New `ProximityChatBox` MonoBehaviour** (Runtime) owns the box, the `ProximityChatLog` and input. Use an Input Action for Talk (Enter, T) and Cancel (Esc) in the existing action map. Same uGUI style as `CompanyApp` (fonts, colours).
- **`PlayerController`:** skip movement and E/F/Space while the box is open; keep look.
- No new magic numbers: radii, fade and line counts come from `SocialTuning`; the 0.3 s turn can live in `IslandTuning`.

## Out of scope

Voice, NPC-to-NPC conversations the player overhears (Phase 3 gossip will use `log.Heard` when it exists), whispering, chat history across scenes.

## Acceptance (Emily's playtest)

1. Enter opens the box bottom-left, you can't walk but can look around; Esc closes it and keeps the draft.
2. Looking at Morgan shows "To Morgan"; looking at empty sky shows "To everyone nearby"; Tab cycles everyone → each visible person → everyone.
3. Morgan turns to face you, shows "…" while thinking, and answers in a bubble over their head and in the log.
4. Someone standing behind you within 8 m is never named in "To" or "Heard by", but can still react to what you said.
5. Walk 10 m away before a reply arrives: it shows as a muffled fragment. Walk 15+ m away: it doesn't appear.
6. Closed box: lines fade after ~8 s; at most 6 visible. Open box: scroll back through the day.
7. A 16-word line is rejected with a red counter; the line budget still applies.
8. The phone (Tab) has group chat, DMs, evidence and alerts, but no in-person talk.
9. Day 0: the `talk` hint mentions Enter, and two spoken lines complete it. The Alex/Greg argument is readable up close and muffled from a distance in the log.
10. All EditMode tests pass in Unity (63 at time of writing).

## PR checklist

- GIF: open the box, look at Morgan, send a line, Morgan turns and answers; then a muffled line from a distance.
- Under **Spec questions**: anything changed or added in Core.
