# Plan: Days 2 and 3 content-complete by Dec 19

**Goal (Emily, 2026-12-14):** by Sat Dec 19 the game plays start to finish (Day 0 → Day 3, culprit reveal, endings) as a portfolio-review WIP. Dec 19-31 is tuning, refinement, playtests and portfolio material. No combat system.

**Who does what:** Claude writes specs + Core logic and tests, and reviews PRs the day they open. Codex implements the Unity side on `codex/<phase>-<topic>` branches. Emily answers story questions, playtests twice (short), and merges.

## Day by day

| Date | Claude | Codex | Emily |
| --- | --- | --- | --- |
| Mon Dec 14 | This plan; story questions; Day 2 spec + Core (`phase-3-day2.md`) | Finish PR #4 / #7 fixes if any | Merge #4 then #7; answer story questions (5 min) |
| Tue Dec 15 | Day 3 spec + Core (boat job, vote, endings, reveal) | Start Day 2 (`codex/phase-3-day2`) | Kick off Codex on Day 2 in Agent HUD |
| Wed Dec 16 | Review Day 2 PR as soon as it opens | Day 2 PR; start Day 3 (`codex/phase-3-day3`) | none |
| Thu Dec 17 | Review Day 2 fixes; review Day 3 PR | Day 3 + endings PR | **Playtest 1 (~20 min):** Day 2 only, using the skip-to-day debug key |
| Fri Dec 18 | Review Day 3 fixes; fill any Core gaps from playtest 1 | Fix playtest 1 notes; Day 3 fixes | Merge Day 2 |
| Sat Dec 19 | Final review; update design doc and README | Last fixes | **Playtest 2 (~45 min):** one full run Day 0 → ending; merge Day 3 |

If Day 3 slips past the 18th, the fallback for the 19th is: Day 2 fully playable, Day 3 = boat vote + endings with the boat push job stubbed (skip straight to the vote).

## Keeping playtests small

- **Skip-to-day debug key** (F2 menu, debug builds only): start Day 1, Day 2 or Day 3 directly with preset clues and values (presets in a ScriptableObject). Emily never has to replay Day 0-1 to test Day 3.
- **Ending preview** (same menu): jump straight to the vote with a chosen preset (e.g. "high respect, C3 found") to check each ending card in seconds.
- Each Codex PR includes a GIF of the new day, so most review happens without opening Unity.

## Scope: in for Dec 19

- **Evening campfire** after Day 1 and Day 2 (one system, used twice): 5 lines, everyone in earshot, fear decay + status spread run here, and one gossip round (NPCs share what they saw while the player was away).
- **Day 2:** SOS sign job (carry logs, 2 per log, slacking visible), C3 multitool in Alex's snack stash, C4 incident report in Priya's bag at the evening campfire, layoff-flavoured HR pings, one scripted opener beat.
- **Day 3:** boat push (3 bodies), C5 still unlockable, the accusation and vote at the boat, endings, a short "what really happened" reveal.
- **Endings:** Promoted, Right call wrong way, Wrong person, Mutiny, Hostile takeover (as text cards with one staged shot each, not cutscenes).

## Cut or deferred (flagged now)

| Item | Status | Why |
| --- | --- | --- |
| Jordan (5th NPC) | Deferred to Dec 27+ if time | Stretch in the design doc; 4 NPCs already carry the mystery |
| Secret ending (keep the multitool hidden) | Cut for Dec 19 | Needs its own decision flow; revisit in tuning week |
| Give food / call in favors | Cut for Dec 19 | New action + memory system; not needed to solve the mystery |
| "Log a concern" with Priya telling the target | Cut for Dec 19 | Nice systemic touch, not on the critical path |
| Real-time NPC-to-NPC gossip while you walk around | Simplified | Gossip happens once per evening at the campfire, from what each NPC actually witnessed |
| Cutscenes, animation, audio | Deferred | Text cards and staged poses are enough for a WIP review |
| Save/load | Cut | Skip-to-day covers testing; a full run is ~45 min |
