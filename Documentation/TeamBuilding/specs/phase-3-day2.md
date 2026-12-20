# Phase 3a: Evening campfire + Day 2 (SOS sign)

**Owner:** Codex (implementation) · **Spec and review:** Claude · **Playtest:** Emily
**Branch:** `codex/phase-3-day2`, from `claude/project-thread-kwdbm6` after PRs #4 and #7 are merged. PR into that same branch.
**Target:** not started as of Dec 20. Build this first, then [survival-and-private-talk.md](survival-and-private-talk.md) on top of it. Emily playtests Day 2 with the skip-to-day menu, so deliverable 7 is not optional.
**Updated Dec 20:** Emily approved the survival loop, overheard NPC talks and private talks. See **Survival and talk** below for what this phase must leave room for.
**Plan:** `Documentation/TeamBuilding/plan-to-dec19.md`. Day 3, the vote and endings come next in `phase-3-day3.md`.

## Goal

After the Day 1 end card the player sits at an **evening campfire** (gossip spreads, fear turns into anger, a 5-line debrief), sleeps, and plays **Day 2**: Sam has publicly accused Morgan in the group chat, the group carries logs for an SOS sign (2 people per log, slacking visible), the player can search **Alex's snack stash** near the log pile for the multitool (C3), and at the **Day 2 campfire** can sneak into **Priya's bag** for the incident report (C4). Everything the player and NPCs do is written to a **run ledger** that Day 3 turns into the ending "receipt".

## Decisions this spec follows (Emily, Dec 14)

- Day 2 opener: Sam posts "i saw morgan's hand" in the group chat and Morgan snaps (provisional, keep it data-driven).
- The ending is a "fact receipt" recap (what really happened, what the player did, what NPCs did, how the player moved each NPC). Day 3 renders it; **this phase must start recording it from Day 1**.
- From Day 1 onward, **everything carries between days**: values, facts revealed, evidence shown, inventory, the player's secret, the ledger and the gossip log. (Only Day 0 → Day 1 is the light ±15 carry-over.)
- (Dec 18-20) The island gets a light survival loop, NPC-to-NPC talks the player can overhear, and private talks with leaks. Spec: `survival-and-private-talk.md`.

## Out of scope

Day 3, boat, vote, endings, receipt UI (next spec). Jordan. Giving food, favors, "log a concern". Audio, cutscenes, save/load. Survival, overheard talks and private talks are built in the next PR (`survival-and-private-talk.md`), but this phase leaves room for them (below).

## What already exists in Core (use it; don't rewrite)

All new Core below has EditMode tests in `Tests/EditMode/DayTwoCoreTests.cs`.

| Need | Use |
| --- | --- |
| Evening rules (fear → anger, gossip, status spread), in that order | `Campfire.RunEvening(graph, presentNpcIds, gossipLog, tuning)` → `EveningReport` |
| Gossip | `GossipLog.Record(socialEvent, appliedChanges, "player")` on every `SocialDirector.Evaluated`; `Campfire.Describe(report, graph, playerName)` for the debrief line |
| Ending receipt data | `RunLedger`: `Begin(graph, day)`, `Day`, `RecordEvent`, `RecordNpcAct`, `RecordClue`, `RecordFact`; `BuildReceipt` (Day 3) |
| Log carrying job | `MultiTripJob(DayTwoContent.SignJobId, SignTrips, BodiesPerTrip, SecondsPerTrip)`: `Tick`, `Current`, `CompletedTrips`, `TripCompleted`, `TakeLeadershipReport` |
| Searching someone's things | `DayTwoContent.SearchSpots()` → `SearchSpot.ToEvent(...)`, `CaughtBy(witnesses)`; new `SocialEventKind.Search` (perceived by sight) |
| Day 2 content | `DayTwoContent.MorningBeats()`, `DayNotifications()`, `CampfireOpener(day)`, `AgendaFit(npcId)`, `Milestones` |
| Debug starts | `DayPreset.Apply(graph, inventory, Evidence.All())`, `DayTwoContent.Presets()` |
| Tuning | `SocialTuning.DayTwoLineBudget` (8), `DayTwoSunsetSeconds` (420), `CampfireLineBudget` (5), `GossipStrength`, `GossipMinTrust`, `GossipMinChange`, `GossipMaxPerListener` |
| Beats, jobs, perception, chat box, app | `BeatScheduler`, `JobState`, `PerceptionService`, `ProximityChat`, `ChatInbox`, `CompanyApp` (as in Day 0/1) |

Generate designer-editable assets from the Core content (like Day 0 and the clues): a `DayTwoAsset` holding the beats, notifications, job numbers, agenda fits, search spots and presets, with an Editor menu "Team Building/Generate Day 2 assets". Runtime reads the asset, not `DayTwoContent` directly.

## Deliverables

### 1. Run state that survives scene loads: `RunState`

Extend the Day 0 → Day 1 hand-off (`DayHandoff` or whatever PR #4 used) into one holder for the whole run: `SocialGraph`, `EvidenceInventory`, player name, `RunLedger`, `GossipLog`, current day. Day 1 → Day 2 → Day 3 pass the same objects; nothing is rebuilt or capped. Every day scene must still start standalone (fresh graph from cast assets, or from a debug preset).

Wire in **Day 1 and Day 2** (both):
- On `SocialDirector.Evaluated(result, changes)`: `gossipLog.Record(event, changes, "player")` and `ledger.RecordEvent(event, changes, "player")`. (You need the event: keep the one you submitted, or add it to the `Evaluated` args.)
- When a clue is picked up: `ledger.RecordClue(clue, "player")`.
- When `FactGate` lets an NPC voice a fact in a reply: `ledger.RecordFact(npcId, reveal)`.
- `ledger.RecordNpcAct(npcId, text)` for these, at most once per NPC per day each: refused the job ("refused to carry logs"), slacked while unwatched ("stopped working when you looked away"), kept working unwatched ("kept working while you were gone"), keep-away fear tell ("kept their distance from you"), walked off. Put the texts in the Day asset.
- `ledger.Day` = the current day; `ledger.Begin(graph, 1)` when Day 1 starts (after carry-over or preset).

### 2. Evening campfire: `CampfireEvening` (Runtime, reusable)

Used after Day 1 and after Day 2, in the same scene as that day.

1. After the day's end card, fade to dusk (lighting/palette swap is enough). NPCs walk to seats around the firepit. The player is free to walk around camp.
2. **Sit down:** E on the log seat at the fire. Report `Milestones.SatAtFire` to the beat scheduler. Then, once:
   - `var report = Campfire.RunEvening(graph, presentNpcIds, gossipLog, tuning)` (present = NPCs at the fire).
   - Show each gossip report in the chat box as a muffled-style system line: `Campfire.Describe(r, graph, playerName)` ("Morgan tells Sam that Jo shoves Alex.").
   - The opener line `CampfireOpener(day)` plays (Priya on Day 1, Morgan on Day 2).
3. **Debrief:** a fresh `LineBudget(CampfireLineBudget)`. The player talks through the normal chat box; witnesses = everyone at the fire (they're all in earshot; use `PerceptionService` anyway). NPC replies go through the normal Director.
4. **Sleep:** E on the player's tent ends the evening (allowed any time after sitting down, or when the budget is spent). Show an evening card: one body-language line per NPC (reuse the Day 1 `BodyLanguage` thresholds and texts) and "Gossip tonight: n stories". Then load the next day.

Level design for the Day 2 evening: Priya's tent is **behind the player's back when seated**, ~10 m from the fire, with a rock between it and two of the seats. The player can leave the fire before sitting or between lines to search her bag (deliverable 5). Whoever is seated facing her tent can see it.

### 3. Day 2 scene: `Assets/TeamBuilding/Scenes/Island_Day2.unity`

Reuse the island (duplicate Day 1 or load it additively; say which in the PR). Day 2 changes:

| Area | Contents | Why (level design) |
| --- | --- | --- |
| Beach (south) | SOS sign site: 3 log slots in an S/O/S layout, visible from the camp | The job's goal is visible from everywhere, so progress is legible |
| Forest edge (east, ~30 m from the beach) | Log pile with one log ready to carry at a time; **Alex's snack stash** 4 m behind the pile, under a tarp | Carrying takes the player away from the pile and back; the stash is only reachable while near the job |
| Path pile → beach (~30 m) | Gentle curve past the rocks | The player can't watch the pile and the sign at once |
| Camp | Firepit with 5 log seats, tents, **Priya's tent with her bag** (evening only) | See deliverable 2 |
| Cliff lookout | Unchanged (C1 already found or still there if the preset doesn't have it) | |

No crate and no tide. Remove Day 1 pickups the player already has (check the inventory).

### 4. Log carrying job: `LogCarryJob` (Runtime)

- `MultiTripJob(SignJobId, SignTrips = 3, BodiesPerTrip = 2, SecondsPerTrip = 35)` from the Day 2 asset.
- Each trip: a log at the pile with 2 carry points (ends of the log). Hold E at a carry point to carry (same input as push). When the effort reaches 2 bodies, the log moves along the path at a speed proportional to progress (kinematic along waypoints, like the crate), and the carriers move with it. Release = the log stops.
- `TripCompleted(i)`: the log snaps into slot `i` of the sign, the next log appears at the pile, and NPCs walk back. Report `Milestones.FirstTrip` after trip 0, `JobDone` after the last.
- Start the job like the crate: first carry, or a line said within `JobStartRange` of the pile. NPC initial behavior from `JobWillingness(npcId, watched: true, DayTwoContent.AgendaFit(npcId))` (Sam +1, Alex −1).
- **Slacking is visible:** NPCs only keep carrying while `KeepsPushing(...)` is true, exactly like the crate. An NPC who stops leaves their end of the log on the ground mid-path.
- Leadership: `TakeLeadershipReport` every frame, submit `WorkAlongside` / `LeadFromBack` like the crate.
- **Sunset:** `DayTwoSunsetSeconds` countdown on the HUD. If it runs out with logs missing, the sign is incomplete: end card says "The sign isn't finished. A plane passes over at dusk." and every NPC who saw it gets a `LeadFromBack` event. Finished sign: "The SOS sign is done." Either way the day continues to the evening (Day 3 doesn't depend on it yet; it may later).
- Line budget for the day: `DayTwoLineBudget`.

### 5. Searching: `SearchPoint` (Runtime)

One component, configured from a `SearchSpot` in the Day 2 asset.

- Prompt "Hold E: search Alex's snack stash". Takes 2 s of holding (put the seconds in `IslandTuning`); moving or releasing cancels.
- When it completes: get witnesses with `PerceptionService.WitnessesOf(SocialEventKind.Search, playerTransform, "player")`, submit `spot.ToEvent(seq, "player", witnesses)` through the event queue, then add the clue to the inventory (`ledger.RecordClue`). The clue is found **whether or not anyone saw**; being seen only has social cost.
- If `spot.CaughtBy(witnesses)`, the owner's next behavior comes from the Director reply as usual (avoid, or a shove at high anger if `ActionPolicy` allows). Don't hard-code a reaction.
- `snack_stash` is available during Day 2's daytime; `priya_bag` only during the Day 2 evening (`SearchSpot.Available`).
- Picking up C3 adds a notification: "Found: Alex's multitool. There are rope fibres in the blade." Picking up C4: "Found: Priya's draft incident report."

### 6. Day 2 story beats and pings

- `BeatScheduler` with `MorningBeats()`. `Say` = speech bubble + chat box line; `GroupChat` / `DirectMessage` / `Notification` = company app (as Day 0). Stage cues:
  - `plane_flyover`: a plane crosses high over the island (a moving primitive is fine) and the beat's text shows as a caption.
  - `alex_guards_pile`: Alex walks to the log pile and stays within 5 m of the stash until the player gets within 6 m of him or the job ends. This is the tell; don't add UI that points at it.
- Timed pings from `DayNotifications()`.
- `SocialDirector.Situation`: add `NpcPromptBuilder.DayTwoSituation` in Core if the Day 1 framing doesn't fit ("Day 2. Greg died yesterday. Sam has accused Morgan in the group chat. Food is low. Everyone is building an SOS sign."). Keep it under 40 words. Mention it under Spec questions if you add it.

### 7. Debug menu: skip to a day (F2, Editor and development builds only)

Emily tests Day 2 without replaying Day 0-1.

- F2 opens a small list: "Start Day 1", then one entry per `DayPreset` in the Day 2 asset ("Day 2: rope + phone, nobody shown", "Day 2: respected lead…", "Day 2: feared lead…"), and "Start Day 2 evening (campfire)" using the typical preset.
- Choosing one builds a fresh `RunState` from the cast assets, applies the preset, calls `ledger.Begin(graph, preset.Day)`, sets the player name to "Riley", and loads that day.
- Day 3 presets will be added to the same menu in the next phase, so keep the list data-driven.

### 8. End of Day 2

End card as Day 1 (sign finished or not, clues found, one body-language line per NPC), then the evening campfire (deliverable 2), then sleep → Day 3. Until Day 3 exists, sleeping shows "Day 3: coming soon" and returns to the title.

## Survival and talk: leave room for them (Dec 20)

Don't build these here; build them in the `survival-and-private-talk.md` PR. Do set this phase up so that PR is small:

- **`RunState`** also holds a `SupplyStash`, a `KeyItemBag`, a `PrivateTalkLog` and an `OverheardLog` (create them now; nothing uses them yet).
- **Day 2 layout** follows the grey box v2 (`level-design/island-greybox.md`, PR 10): forage spots for water, food, firewood and materials, key items, and the talk spots. Each spot gets an empty marker GameObject with its id. Each has cover nearby (rock, tree or tent) within 6-10 m, so the player can sneak close enough to overhear.
- **Alex's snack stash** stays a `SearchSpot` here. In the next PR it becomes a private `ForageSpot` (food) that still holds C3.
- **Campfire order** (`CampfireEvening`): sit down → *(next PR: `CampfireFuel.Light`, then the dinner panel, `Rationing.Serve`)* → `Campfire.RunEvening` → *(next PR: `PrivateTalkLog.SpreadLeaks`)* → opener → debrief → sleep. Keep it as a list of steps, so the next PR can insert into it.
- **Day 2 morning:** after `d2_brief`, the next PR adds the quota notification and sends NPCs to forage spots before the SOS job. Keep the job start trigger as it is (first carry, or a line near the pile).

## Acceptance

### Automated (EditMode, must pass)

All existing tests plus `DayTwoCoreTests` (13 tests). 86 total at the time of writing. Add tests for any new Core you write.

### Manual (run once in the Editor, tick in the PR)

LM Studio running.

1. Play Day 1 to the end card. You're taken to the campfire at dusk; NPCs sit down. Sit: Priya's opener plays and the chat box shows 0+ gossip lines. If you shoved someone during Day 1 in front of only one NPC, at least one other NPC hears about it (F1 panel shows their Fear rising at the fire).
2. Debrief: "Lines left" shows 5. Spend them; then sleep. Evening card shows. Day 2 loads with the **same** values as the end of the evening (compare in F1) and the same inventory.
3. F2 → "Day 2: rope + phone": Day 2 starts directly. Sam's accusation and Morgan's reply arrive in the group chat within ~10 s; the plane passes; Morgan says the SOS line.
4. Try to carry a log alone: it doesn't move. With one willing NPC: it moves; the sign slot fills when it arrives; the next log appears.
5. Walk to the beach while an NPC with low Respect and Trust is carrying with someone: they put their end down within ~2 s. Look back: they resume.
6. After the first log, Alex goes to the pile and lingers near the stash. Search the stash with Alex watching: the F1 log shows a `Search` event with Alex as a witness and his Anger rising; C3 is in the Evidence tab. In another run (F2 again), search it while Alex is at the beach: C3 is found and no `Search` witness includes Alex.
7. Let the sunset timer run out with a log missing: the end card says the sign isn't finished.
8. Day 2 evening: leave the fire, search Priya's bag from behind the rock while she's seated facing away: C4 found, Priya isn't a witness. Repeat in view of her: she is.
9. Morgan's Day 2 opener plays when you sit. Sleep shows "Day 3: coming soon".
10. F2 presets "respected" and "feared" start Day 2 with visibly different behavior at the log pile (feared: NPCs stop carrying when you look away; respected: most keep going).
11. Zero Console errors over a full Day 1 → Day 2 evening run.

## PR checklist

- [ ] Branch `codex/phase-3-day2`, description per `AGENTS.md` (Summary, How to test, Acceptance checklist, Spec questions, GIF)
- [ ] GIF: a log trip with one NPC slacking when unwatched, and the stash search
- [ ] Top-down screenshot of the Day 2 layout (pile, stash, path, sign, Priya's tent)
- [ ] `.meta` files and the new scene committed; `Island_Day2` added to Build Settings
- [ ] No NPC ids, thresholds or authored text in MonoBehaviours (everything from the Day 2 asset or `SocialTuning`)
- [ ] Input System only
