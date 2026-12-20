# Day 1 update: survival, the rope hook, NPC talks and the phone

**Owner:** Codex (Unity side) · **Core, spec and review:** Claude (Core done, PR 9) · **Playtest:** Emily
**Branch:** `codex/day1-update`, from `claude/project-thread-kwdbm6` after `codex/survival-and-talk` merges (it needs the stash, talks and campfire pieces). PR into that branch.
**Why:** Day 1 (`phase-2-day1-slice.md`, PR 2) was built before the survival loop, NPC talks and private talks (Dec 18-20). This brings it in line with Days 2-3, so a full run plays the same way every day.

## Goal

Day 1 morning, a few hours after Greg's death. The app posts the first quota, which includes **rope for the shelter**. The player and NPCs split up to forage. Whoever goes for the trust-fall rope at the lookout finds it **cut halfway**: that's the moment the player starts investigating. The crate still has to come up before the tide; inside is the **emergency radio, missing its battery**. NPCs talk among themselves at the spring, the grove, the wreck and camp; DMs and group chat keep the phone busy. Day 1 now ends at the **evening campfire** (fire, dinner, gossip, leaks), like Day 2.

## What changes

| Area | Before | After |
| --- | --- | --- |
| Scene | `Island_Day1.unity` (60 x 60 m) | The grey box v2 island (`level-design/island-greybox.md`; the "Day 1 gameplay" build already brings the Day 1 rig across). Positions of camp, shore, lookout and the crate don't change. |
| Opening | App opens on Greg's last message | Same message as a toast, then `IslandTalkContent.PhoneBeats(1)` |
| Notifications | Fixed list in `NotificationScheduleAsset` (0 s "Welcome… hydrate") | Drop the 0 s welcome (tone-deaf after a death); keep the 60/180/300 s pings; the quota and condolence come from `PhoneBeats(1)` |
| Job | Crate before the tide | Crate before the tide **plus** the Day 1 quota: food 4, water 4, firewood 3, materials (rope) 1 |
| C1 | Pickup at the anchor tree | Forage spot `lookout_rope` (materials, yield 1, `ClueId` = C1). Gathering it gives the rope unit and C1 together, and reports `IslandTalkContent.RopeFound` |
| Crate | Just a crate | When it reaches camp: caption "The crate holds tins, a tarp and the emergency radio. The battery slot is empty." Put the radio object at camp (used by `KeyItems.InstallRadioBattery` on Day 2-3) |
| NPC talks | None | `IslandTalkContent.Conversations(1)`: 4 talks (spring, coconut grove, wreck, camp) |
| End | End card, then Day 2 | End card, then `CampfireEvening` (fire → dinner → gossip → leaks → opener → debrief → sleep), then Day 2 |

## Deliverables

1. **Quota and stash.** At day start: `stash.NewDay()`, post the quota notification from `PhoneBeats(1)` (`d1_quota`), and show quota progress on the HUD (the 4 supply icons with "have/need"). Sunset = the tide timer running out or the crate arriving, whichever is later, capped at `DayOneTideSeconds` + 60 s. Then `DailyQuota(4, 4, 1, 3).CheckAtSunset(...)`.
2. **Morning brief.** Morgan (`Say`): "Rope's still up at the lookout. Someone go get it." Then each NPC walks to a forage spot: Priya → spring, Sam → coconut grove, Alex → wreck debris, Morgan → camp/crate. They forage as in the survival spec.
3. **The rope hook.**
   - The lookout rope is a forage spot holding C1. Notification on pickup: "This rope didn't snap. It's been cut halfway through."
   - **Never missable:** if nobody has gathered it by 240 s, Morgan walks up and brings it back. The rope unit goes to the stash with `ledger.RecordNpcAct("morgan", "fetched the rope you never went for")`. C1 then sits in the stash at camp (an `EvidencePickup` on the supply pile), and `RopeFound` is reported when the player picks it up.
4. **Talks and phone.** One `BeatScheduler` for `PhoneBeats(1)`; talks scheduled from `Conversations(1)`; `OverheardLog.Schedule` each at day start. Milestones to report: `job_started`, `job_done` (crate at camp), `RopeFound`.
5. **Private talks and reactions** work as on Day 2 (pull aside G, DMs, suspicion, leaks, `IslandTalkContent.Reactions()`).
6. **Evening.** Reuse `CampfireEvening` from Day 2 with `CampfireOpener(1)` (Priya: "I think we should agree it was an accident…"). The Day 1 → Day 2 hand-off goes through `RunState` (everything carries).
7. **F2:** "Start Day 1" now starts the updated Day 1.

## Acceptance (manual)

1. Start Day 1: the condolence notification, then Priya's and Morgan's group messages, then the quota toast.
2. Go to the lookout and gather the rope: C1 is in Evidence and the "cut halfway" notification shows. Sam's DM "did u find something up there?" arrives ~6 s later.
3. In another run, never go to the lookout: at ~240 s Morgan fetches it, and C1 can be picked up from the supply pile at camp.
4. Sneak up behind the spring at ~45 s: hear Priya and Morgan clearly; Morgan's "You pulled me aside" line unlocks `m2_priya_pulled_aside` in F1. Walk up in the open: cover lines.
5. Haul the crate: the radio caption shows and the radio stands at camp.
6. End of day: the campfire with fire (if 3 firewood), dinner panel, gossip lines, Priya's opener, 5 debrief lines, sleep → Day 2 with the same values and stash.
7. Zero Console errors from Day 0 → Day 2 morning.
