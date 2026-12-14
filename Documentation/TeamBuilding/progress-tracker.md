# Team Building: progress tracker (Dec 14 → Dec 31, 2026)

Self-contained checklist for tracking progress. Tick `[x]` when an item is done. Owners: **Emily** (owns the game, playtests, merges PRs), **Claude** (specs, Core C# logic + tests, PR reviews), **Codex** (implements Unity side on its own branch, opens PRs).

## What the game is

*Team Building* is a dark-humor social detective game in Unity 6 (6000.6.4f1). The player is acting team lead of 4 coworkers (Morgan, Sam, Alex, Priya) stranded on an island after their manager Greg died in a trust fall. NPCs talk through a local LLM (LM Studio), but the truth is authored: **Alex cut the safety rope** to injure Greg and delay an expense audit. The player has 3 days to find out, while their leadership (Trust, Respect, Fear, Anger) decides whether the group follows them.

- Repo: `KURO74707/LLM-Driven-Social-AI-Authoring-System`. All game code in `Assets/TeamBuilding/`. Specs in `Documentation/TeamBuilding/specs/`. Rules in `AGENTS.md`.
- Days: **Day 0** arrival tutorial (Greg alive) → **Day 1** haul crate, find rope (C1) + Greg's phone (C2) → evening campfire → **Day 2** build SOS sign from logs, find multitool (C3) + incident report (C4) → evening campfire → **Day 3** push the boat, accusation, vote, ending.

## Goals

- **Dec 19:** portfolio-review ready as a WIP. Day 0 → Day 3 plays start to finish, including the culprit reveal and endings.
- **Dec 31:** fully portfolio ready (tuned, playtested, portfolio documents done).
- **Out of scope:** combat system.

## Locked decisions (Dec 14)

- [x] Boat fits 4 of the 5 people: exactly one person stays behind, and that's the player's accusation (if the group goes along).
- [x] Accusation at the boat: the player makes a case in 3 lines (can show evidence), then each NPC votes. An NPC sides with the player if Respect or Fear toward the player is high enough; otherwise they vote on their own suspicion (Sam → Morgan; Morgan → the player if he knows the player's secret, else Sam; Priya → "accident, nobody"; Alex → Morgan).
- [x] Ending ends with a **"fact receipt" recap post**: what really happened, what the player did, what each NPC did, and how the player influenced each NPC (start → end values and the biggest cause).
- [x] Day 2 opener (provisional): Sam posts "I saw Morgan's hand" in the group chat; Morgan snaps.
- [x] Endings for Dec 19: Promoted, Right call wrong way, Wrong person, Mutiny, Hostile takeover (text cards + one staged shot each).
- [x] Camera: over-the-shoulder; talking = bottom-left chat box; art = low-res olive pixel look (all done earlier).

## Cut or deferred

- [ ] Jordan (5th NPC): deferred to Dec 27+ only if time allows.
- Secret ending (keep the multitool hidden): cut for Dec 19, revisit in tuning week.
- Give food / call in favors: cut for Dec 19.
- "Log a concern" with Priya telling the target: cut for Dec 19.
- Real-time NPC gossip while walking around: simplified to one gossip round per evening at the campfire.
- Cutscenes, animation, audio, save/load: deferred or cut.

## Phase 1: content-complete (Dec 14-19)

### Mon Dec 14
- [x] **Emily:** merge PR #4 (Day 0), then PR #7 (pixel art).
- [x] **Emily:** answer the 4 story questions.
- [x] **Claude:** day-by-day plan (`Documentation/TeamBuilding/plan-to-dec19.md`).
- [x] **Claude:** Day 2 + campfire spec (`specs/phase-3-day2.md`) and Core logic with tests (gossip, campfire, multi-trip log job, search spots, debug presets, run ledger for the receipt). Open PR.

### Tue Dec 15
- [ ] **Emily:** merge Claude's Day 2 spec PR; start Codex on Day 2 in Agent HUD (branch `codex/phase-3-day2`).
- [ ] **Claude:** Day 3 spec (`specs/phase-3-day3.md`) + Core: boat push (3 bodies), vote rules, ending resolver, receipt text, Day 3 debug presets. Open PR.
- [ ] **Codex:** start Day 2.

### Wed Dec 16
- [ ] **Codex:** open Day 2 PR (with GIF); start Day 3 on `codex/phase-3-day3`.
- [ ] **Claude:** review the Day 2 PR the same day.
- [ ] **Emily:** merge the Day 3 spec PR.

### Thu Dec 17
- [ ] **Emily:** Playtest 1, about 20 min: Day 2 only, using the skip-to-day debug menu (F2). Note what felt off.
- [ ] **Codex:** open Day 3 + endings PR.
- [ ] **Claude:** review Day 2 fixes and the Day 3 PR.

### Fri Dec 18
- [ ] **Codex:** fix playtest 1 notes and Day 3 review comments.
- [ ] **Claude:** fill any Core gaps from playtest 1.
- [ ] **Emily:** merge Day 2.

### Sat Dec 19: content complete
- [ ] **Emily:** Playtest 2, about 45 min: one full run Day 0 → ending receipt.
- [ ] **Emily:** merge Day 3.
- [ ] **Claude:** update the design doc and README to match what shipped.
- [ ] **Done when:** a full run reaches an ending card and the receipt, with zero Console errors.
- Fallback if Day 3 slips: Day 2 fully playable; Day 3 = vote + endings with the boat push stubbed.

## Phase 2: tuning, refinement, playtests (Dec 20-31)

### Dec 20-23: tuning
- [ ] **Emily:** 3+ outside playtesters (friends/classmates), 20-30 min each; write notes (what they tried, surprises, confusion).
- [ ] **Claude:** turn notes into a tuning list; adjust `SocialTuning` numbers (gates, decay, gossip strength, timers) and document one before/after change.
- [ ] **Codex:** fix bugs and polish from the tuning list.
- [ ] Check every ending is reachable (use the ending preview in the F2 menu).

### Dec 24-27: refinement
- [ ] Second round of 2+ playtesters (5+ total for the portfolio).
- [ ] UI and readability pass (chat box, phone, receipt).
- [ ] Optional if ahead: Secret ending, Jordan.

### Dec 28-31: portfolio material
- [ ] One-page design doc (pillars, core loop, 15-word rule).
- [ ] Tuning sheet (every value, what moves it, gates, one before/after change).
- [ ] Annotated top-down island map (sightlines, earshot zones, private spots, clue placement).
- [ ] Authoring demo: making a new suspect in the Inspector.
- [ ] Playtest notes summary (5+ testers, what changed).
- [ ] 90-second video with the social graph panel on screen.
- [ ] Short postmortem (what worked, what was cut, why).
- [ ] **Dec 31: fully portfolio ready.**

## PR log

| PR | What | Status |
| --- | --- | --- |
| #1 | Phase 1 social systems (base branch for everything) | Open into `main` |
| #2 | Day 1 playable slice | Merged |
| #3 | Over-the-shoulder camera | Merged |
| #4 | Day 0 arrival + tutorial | Merged |
| #5 | Face-to-face chat box (Core + spec) | Merged |
| #6 | Pixel art spec | Merged |
| #7 | Pixel art implementation | Merged (Claude resolved UI conflicts with #4; confirm it compiles in Unity) |
| #8 | Plan, tracker, Day 2 spec + Core | Open, waiting for Emily's merge |
