# Phase 3b: Day 3, the boat, the vote, endings and the fact receipt

**Owner:** Codex (Unity side) · **Core, spec and review:** Claude (Core done, PR 9) · **Playtest:** Emily
**Branch:** `codex/phase-3-day3`, from `claude/project-thread-kwdbm6` after Day 2 (`codex/phase-3-day2`) and PR 9 merge. PR into that branch.
**Builds on:** `phase-3-day2.md` (RunState, CampfireEvening, F2 menu, run ledger) and `survival-and-private-talk.md` (stash, key items, talks, leaks).
**Dialogue:** every line is written. See `Core/DayThreeContent.cs`, `Core/IslandTalkContent.cs` (day 3) and the readable `Documentation/TeamBuilding/dialogue-script.md`.

## Goal

After the Day 2 evening, the player wakes on Day 3. It's the last morning, and everyone's nervous. **A ship appears** (early if the player fixed the radio). If anyone signalled it (finished SOS sign, radio or flare), it stops; otherwise it passes, costs the leader, and comes back at dusk. The group **pushes the wrecked boat into the water** (3 bodies). **The boat fits 4 of 5.** The player **accuses** someone, makes a **3-line case** (and can show evidence), and **everyone votes**. The ending card plays, then the **fact receipt**: what really happened, and how the player got here.

## Decisions this spec follows

- Emily, Dec 14: the boat fits 4 of 5; one person stays behind, and that's the player's accusation if the group goes along. Endings for the review build: Promoted, Right call wrong way, Wrong person, Mutiny, Hostile takeover. The receipt recaps the truth, what the player did, what each NPC did, and how the player moved each NPC.
- Emily, Dec 14: vote rule. An NPC sides with the player if Respect or Fear toward the player is high enough. Otherwise they vote their own suspicion: Sam → Morgan; Morgan → the player if he knows their secret, else Sam; Priya → "accident, nobody"; Alex → Morgan.
- Dec 20 (this spec, flag in review if Emily disagrees):
  - Anyone who's seen the multitool (C3) or Sam's photo (C5) suspects Alex instead.
  - Anyone who knows the player's secret and has Trust below 40 suspects the player. That adds a 6th ending, **Voted off the island**, so leaks and careless reveals of Greg's phone have a real cost.
  - The flare, the radio and the SOS sign decide whether the ship stops (from the key items in the survival spec).
- Secret ending (keep the multitool hidden): still cut.

## Out of scope

The secret ending, Jordan, a second ship pass as a scene (dusk is a time skip), cutscenes, audio, save/load.

## What already exists in Core (use it; don't rewrite)

All in PR 9, with tests in `DayThreeTests.cs`:

| Need | Use |
| --- | --- |
| Ship timing and stopping | `ShipArrival.ArrivesAt(radioCalled, tuning)`, `Stops(radioCalled, signFinished, flareFiredInSight)`, `Missed(graph, tuning)` |
| Flare | `KeyItems.FireFlare(bag, shipInSight)` (true = stops, false = wasted, null = no flare) |
| Boat push | `JobState(DayThreeContent.BoatJobId, BoatBodies = 3, BoatSecondsAtRequiredEffort = 30)`, the same as the crate |
| Mutiny and takeover (before the vote) | `EndingResolver.BeforeVote(graph, DayThreeContent.RivalId, tuning)`: non-null = skip the vote |
| The vote | `VoteRules.Cast(graph, accusedId, voterIds, DayThreeContent.OwnSuspicion, tuning)` returns `VoteResult` (ballots with reasons, tally, `StaysBehind`) |
| The ending | `EndingResolver.AfterVote(graph, vote, DayThreeContent.CulpritId, tuning)` returns `EndingResult` |
| Text | `DayThreeContent.AccusedLine(npc)`, `VoteLine(npc, reason)` ([Target] = name), `EndingTitle/EndingText(ending)` ([Stays] = name), `WhatReallyHappened` |
| Beats | `DayThreeContent.MorningBeats()` + `IslandTalkContent.PhoneBeats(3)` in one `BeatScheduler`; milestones in `DayThreeContent.Milestones` |
| NPC talks | `IslandTalkContent.Conversations(3)` (3 talks: dock, camp, beach), played as in the survival spec |
| Receipt data | `RunLedger.BuildReceipt(graph)`, `OverheardLog.Missed(day)`, `PrivateTalkLog.Talks` (leaked ones), the ledger's rationing entries |
| Debug starts | `DayThreeContent.Presets()` (`DayThreePreset`: preset, `SignFinished`, `RadioCalled`, rival respect, expected ending) |
| Tuning | `SocialTuning`: `DayThreeLineBudget` 8, `DayThreeShipSeconds` 240, `RadioShipSeconds` 30, `ShipInSightSeconds` 90, `ShipMissedAnger/Respect` 8/6, `BoatBodies` 3, `AccusationLineBudget` 3, `VoteFollowRespect/Fear` 60/60, `MutinyMinFear/Anger` 60/70, `PromotedMinRespect` 60 |

Generate a `DayThreeAsset` from the Core content (Editor menu "Team Building/Generate Day 3 assets"), like Day 2.

## Deliverables

### 1. Day 3 scene: `Island_Day3.unity`

Use the grey box v2 layout (`level-design/island-greybox.md`), like Day 2. Day 3 changes:

- **Dock (south-east):** the wrecked boat on rollers at the waterline, with 3 push points on the stern. A 4-seat bench is visible in the boat; you can count the seats before the vote.
- **Horizon:** the ship. A simple primitive that moves in from the east, stops ~200 m offshore if signalled, otherwise crosses and leaves.
- **Camp radio:** if the battery wasn't installed on Day 2, it's still installable on Day 3 morning, before the ship. That makes the ship come early only if it's done before `ArrivesAt(false)`.
- SOS sign as Day 2 left it (finished or not).
- No quota on Day 3: the morning is free for talking, foraging (it still feeds the receipt) and searching. Forage spots still work.

### 2. Morning and the ship

1. Beats from `MorningBeats()` + `PhoneBeats(3)`; talks from `Conversations(3)`.
2. At `ArrivesAt(radioCalled)`, report `ShipSighted`; the ship comes into view; the HUD shows a `ShipInSightSeconds` countdown **only if the player holds the flare** ("Fire flare: F").
3. The ship stops if `Stops(radioCalled, signFinished, flareFired)`. Report `ShipStopped` and continue.
4. Otherwise it crosses and leaves. Call `ShipArrival.Missed(graph, tuning)`, show the caption "The ship doesn't see you. It's gone.", fade to dusk ("It comes back at dusk."), then report `ShipStopped`. Firing the flare outside the window: `FireFlare(bag, false)` (wasted), and every NPC sees it.

### 3. Boat push: `BoatPushJob`

Same as the crate (`JobState`, push points, slacking when unwatched, `TakeLeadershipReport`). It needs 3 bodies. When done, report `BoatLaunched`; NPCs walk to the dock and stand in a half circle facing the player.

### 4. Accusation and vote: `AccusationScene`

1. **Before anything:** `EndingResolver.BeforeVote(...)`. If it returns **Mutiny**: NPCs walk past the player into the boat and push off; skip to the ending. If **Hostile takeover**: Morgan says "I'll decide." and everyone moves to Morgan's side; skip to the ending.
2. **Accuse:** a picker listing the 4 NPCs (plus the player's name, greyed: "You can't vote yourself off"). Choosing one reports `Accused`. The accused answers with `AccusedLine(id)` (bubble + chat box).
3. **Make your case:** a fresh `LineBudget(AccusationLineBudget)`. Talk with the normal chat box; everyone at the dock witnesses every line. Showing evidence works as usual (Evidence page, "Show to" = everyone). The Director scores lines and evidence, so values can still move here; FactGate can still reveal facts (Alex can still confess at the boat). "Call the vote" button once at least 1 line is spent, or automatically when the budget runs out.
4. **Vote:** `VoteRules.Cast(...)`, then show the ballots **one at a time**, 1.5 s apart, in the order Priya, Sam, Alex, Morgan (Morgan last for drama). Each NPC says `VoteLine(id, reason)` with [Target] filled in, and turns to face the person they vote for. A small tally board shows the counts.
5. **Result:** `EndingResolver.AfterVote(...)`, then the ending (5).

### 5. Ending card

Full-screen card: `EndingTitle`, `EndingText` (with [Stays]), and one staged shot: the boat leaving with the right people in it, and whoever stays on the dock. Hold for a click, then the receipt.

### 6. The fact receipt (`ReceiptView`, a long scrolling phone-style page)

Sections, in order:

1. **What really happened:** `DayThreeContent.WhatReallyHappened`.
2. **Your ending:** title, and the vote, as one line per ballot ("Sam voted Alex: followed you (respect)").
3. **What you did:** `receipt.PlayerHighlights` (up to 5).
4. **Your coworkers:** one block per NPC: start → end values (four small bars), "Biggest influence: …", what they did, what they told you (facts; mark fear lies "[lie]").
5. **Evidence:** clues found, and the ones you never found, as grey rows with their location ("C5 Sam's photo: Sam would have shown you at Trust 65").
6. **What you missed:** `OverheardLog.Missed(1..3)` summaries, and private talks that leaked ("Sam told Morgan what you said on Day 2").
7. **Supplies:** quotas met per day, who you fed and starved (ledger), cold nights.
8. Buttons: "Play again" (title) and "Copy receipt" (plain text to the clipboard, for sharing).

### 7. F2 menu: Day 3 presets and ending preview

- One entry per `DayThreeContent.Presets()` ("Day 3: respected lead, all clues", …). It applies the preset and its `SignFinished`/`RadioCalled`, sets player name "Riley", and loads Day 3.
- "Ending preview" submenu: for each preset, skip straight to step 4.1 (the accusation) with the boat already launched. This lets Emily check every ending in seconds.

## Acceptance

### Automated (EditMode, must pass)

126 tests at the time of writing, including `DayThreeTests` (ship, vote rules, own suspicion, ties, voted off, every preset reaching its ending, text coverage).

### Manual (run once in the Editor, tick in the PR)

1. F2 → "Day 3: respected lead": the ship appears at ~240 s and stops (sign finished). Push the boat with 2 NPCs. Accuse Alex: 4 votes for Alex → **Promoted**, then the receipt.
2. F2 → "Day 3: radio fixed": the ship appears within ~30 s.
3. F2 → "Day 3: no sign, no radio": the ship passes; F1 shows Anger up and Respect down for everyone; dusk; the ship returns. Accuse Alex: Morgan stays → **Wrong person**.
4. Same preset, but pick up the flare first (debug: add to bag) and fire it while the ship is in sight: it stops.
5. Ending preview: "feared" → **Right call, wrong way**; "mutiny" → **Mutiny** (no vote); "takeover" → **Hostile takeover** (no vote).
6. Show Greg's phone to Sam and Alex with low Trust, then accuse Priya: the vote leaves the player → **Voted off the island**.
7. At the boat, show the multitool to Morgan during your 3 lines: Morgan now votes Alex even without following you.
8. The receipt lists at least one missed talk and one never-found clue when you skipped them.
9. Zero Console errors over a full Day 2 evening → Day 3 → receipt run.

## PR checklist

- [ ] Description per `AGENTS.md` (Summary, How to test, Acceptance checklist, Spec questions, GIF)
- [ ] GIF: the vote with ballots appearing one by one, then the ending card
- [ ] Screenshot of a full receipt
- [ ] `Island_Day3` in Build Settings; `.meta` files committed
- [ ] No NPC ids, thresholds or authored text in MonoBehaviours
