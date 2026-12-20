# Prototype v1 (Dec 20, due before 2 AM): short full run

**Goal:** one sitting, start to ending: **Day 1 on the grey box island → evening campfire → Day 3 accusation, vote, ending card and fact receipt.** Day 2, the ship and the boat push are skipped tonight (the full versions stay in their specs).
**Base branch:** `claude/project-thread-h2u48u` (= `claude/project-thread-kwdbm6` + PR 10 grey box + PR 9 Core/dialogue). Codex branch: `codex/prototype-v1-day1`, PR into `claude/project-thread-h2u48u`.
**Scene:** `Island_Greybox.unity` from **Team Building > Build Island Grey Box (Day 1 gameplay)**. Rebuilding overwrites the scene, so anything Codex adds must be added **by the builder** (`IslandGreyboxBuilder.cs`) or by a runtime component that finds the markers by name, not by hand edits.
**Rules:** `AGENTS.md`. Core is done and tested: use it, don't rewrite it. No new Core without a test.

## Split

| Part | Who | Where |
| --- | --- | --- |
| Run state (stash, ledger, gossip, overheard log), campfire evening, Day 3 accusation → vote → ending → receipt, F6/F7 debug | **Claude (done in this branch)** | `Runtime/PrototypeRun.cs` (IMGUI overlay, adds itself to the Day 1 GameSession) |
| Day 1 world: foraging, quota HUD, rope hook, NPC talks, phone beats | **Codex** | below |

`PrototypeRun` takes over when the Day 1 timer ends (`GameSession.Running` goes false). It reads **`PrototypeRun.Stash`** for the fire and dinner, and **`PrototypeRun.Ledger` / `Gossip`** for the receipt. Codex writes into those; it doesn't build its own.

```csharp
var run = GetComponent<PrototypeRun>();   // on the GameSession object
run.Stash        // SupplyStash: Gather(spot, actorId, day) / Add(...)
run.Ledger       // RunLedger: RecordNpcAct, RecordFact (RecordClue + RecordEvent are already wired)
run.Overheard    // OverheardLog for the Day 1 talks
run.Quota        // DailyQuota(food 4, water 4, materials 1, firewood 3)
run.Milestone(id) // report "job_started", "job_done", IslandTalkContent.RopeFound
```

## Codex tasks, in priority order (stop where time runs out; each one is playable on its own)

1. **Forage spots (must).** A `ForageSpotMarker` MonoBehaviour on each grey box marker named by spot id (`spring`, `rain_tarps`, `jungle_stream`, `coconut_grove`, `fruit_trees`, `tide_pools`, `wreck_cans`, `driftwood`, `west_deadfall`, `jungle_deadfall`, `wreck_debris`, `vines`, `palm_fronds`, `lookout_rope`; skip `lagoon_fishing` tonight). Each builds a Core `ForageSpot` (supply and yield from the table in `survival-and-private-talk.md` §A; yield 3 unless the table says otherwise). Player holds **E for `IslandTuning.ForageSeconds` (1.5 s)** near it → `run.Stash.Gather(spot, "player", 1)` → caption "+1 Water". Empty spots grey out.
2. **Quota HUD (must).** Top-right: 4 icons "Water 2/4 · Food 1/4 · Firewood 0/3 · Materials 0/1". Post the quota toast at day start (`IslandTalkContent.PhoneBeats(1)` `d1_quota`, or plain `app.Notify`). Call `run.Stash.NewDay()` at day start. `PrototypeRun` runs `Quota.CheckAtSunset` itself.
3. **Rope hook (must).** `lookout_rope` = Materials, yield 1, `ClueId = c1_cut_rope`. Gathering it adds C1 to `game.inventory` and shows "This rope didn't snap. It's been cut halfway through." Then `run.Milestone(IslandTalkContent.RopeFound)`. Remove/disable the old standalone C1 pickup so the rope is only found by foraging. Never-missable fallback (Morgan fetches it at 240 s) is a should, not a must.
4. **Phone beats (should).** Schedule `IslandTalkContent.PhoneBeats(1)` with the existing `BeatScheduler` into `CompanyApp` (notifications, group chat, DMs) as Day 0 does. Drop the 0 s "Welcome… hydrate" notification.
5. **NPC talks (should).** For `IslandTalkContent.Conversations(1)`: at the talk's time (`DelaySeconds`, after `AfterMilestone` if set) the two speakers walk (NavMeshAgent) to the spot marker and say the lines one by one, ~3 s apart, as NpcBody bubbles. Player within 8 m = clear line, 8-14 m = muffled ("…"), farther = nothing. If a speaker sees the player (`Candor.SeesPlayer` / `SpeaksFreely`), use the line's `CoverText`. Record with `run.Overheard.Record(...)`; when it returns a `FactReveal`, `run.Ledger.RecordFact(speakerId, reveal)`. NPCs go back to what they were doing after.
6. **NPC foraging (could).** NPCs not in a talk walk to a spot and add 1 unit every `NpcForageSeconds` (20 s) while `KeepsPushing` is true. Skip if short on time; the crate job keeps them busy.

The crate job and the tide timer stay as they are. Day 1 ends the same way (timer or crate), then `PrototypeRun` takes over.

## Acceptance (Emily, in the Editor)

1. Build the grey box (Day 1 gameplay), Play, enter a name.
2. Gather at 3 different spots; the HUD counts go up. Gather the lookout rope: C1 in Evidence and the "cut halfway" line.
3. (If 5 is in) stand near the spring at ~45 s and hear Priya and Morgan.
4. Let the day end → campfire card (fire or cold night, dinner, gossip, opener) → **Sleep** → Day 3 → accuse, pick evidence, 3 lines → votes → ending card → receipt.
5. **F6** jumps straight to the campfire; **F7** jumps to the Day 3 accusation with a preset picker (all 6 endings reachable).
6. Zero Console errors.
