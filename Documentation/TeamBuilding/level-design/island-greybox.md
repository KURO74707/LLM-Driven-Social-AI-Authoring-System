# Island grey box (layout v1)

**Status:** first grey box for one round of testing (Dec 20). Layout approved by Emily: grow the island to ~100 x 70 m, keep camp, beach and lookout where they are.

![Layout v1](island-layout-v1.png)

## Build it

1. Import **Gridbox Prototype Materials** from the Asset Store (Package Manager > My Assets). It's the only new package.
2. **Team Building > Build Island Grey Box (Day 1 gameplay)**. This writes `Assets/TeamBuilding/Scenes/Island_Greybox.unity` (plus its NavMesh) and one URP material per role in `Assets/TeamBuilding/Art/Greybox/`. The Console lists which Gridbox texture each role picked. Without the package it still builds, in flat colours.
3. Start LM Studio as for Day 1, then press Play. Rebuilding overwrites the scene, so make hand edits in a copy.

**What the Day 1 build brings in.** The builder lifts the gameplay rig out of `Island_Day1.unity` and drops it on the grey box at the same x/z (camp, shore and lookout didn't move), keeping each object's height above the ground. That covers the GameSession object with the LLM director, LLMClient, company app, perception and event queue; the player (`Lead`, PlayerController and camera); Morgan, Sam, Alex and Priya (NpcBody + NavMeshAgent); the crate job, its drop point and the tide; and the C1 rope and C2 phone pickups. The NavMesh is rebaked on the grey box (`Island_Greybox_NavMesh.asset`). `Island_Day1.unity` is never saved or changed. The pixel/olive art pass is off in the grey box (`GameSession.pixelArt`) so the Gridbox colours stay readable.

**Walk only** (`Team Building > Build Island Grey Box (walk only)`) builds the same island with a stand-alone walker and no NPCs or LLM, for quick layout checks.

## Colour key

| Gridbox colour | Means |
| --- | --- |
| Grey1 | Walkable ground (main surface) |
| Light grey / white | Sand, paths, camp, tents |
| Dark grey | Cliffs, rocks, bushes, tree trunks: anything on the `Occluder` layer that blocks sight |
| Blue | Water: spring, tide pools, sea |
| Orange | Food forage spots, Alex's stash |
| Yellow | Materials forage spots, logs, crate |
| Red | Clues (C1 rope, C2 bag, C3 multitool) |
| Green | NPC stand-ins at the overheard talks (the dark nub shows which way they face) |
| Purple | Pull-aside spots and the ridge back path |

## Test panel (top left)

- **Each talk T1-T5:** distance to the nearest speaker, what you'd hear (clear 8 m, muffled 14 m, from `ProximityChat.Hears`), and **SEEN** if a speaker would notice you (within `CandorNoticeRadius` 10 m, line of sight, inside their view angle).
- **Pull-aside:** "private here" when every stand-in is at least 12 m away (`PrivateTalkMinDistance`).
- **F5** starts and stops a stopwatch for walk times. **F4** toggles the earshot rings and the green talk stand-ins. **F3** hides the panel. (F1, T, Enter, E, F and Tab keep their game meanings.) In walk-only mode **Shift** sprints (times don't count while sprinting).

## What to check this round

1. Walk camp to each spot with the stopwatch. Target: 5-10 s from camp to any spot, under 45 s for the tide-pool round trip.
2. Sneak into clear earshot (8 m) of each talk without SEEN. T2 (grove) should be easy, T4 (open beach) hard.
3. Walk up to each talk in the open: you should be SEEN before you can hear them clearly.
4. Stand on the lookout: you should see most of the island and hear nothing.
5. Check the three pull-aside spots say "private here", and note which ones camp can see.
6. Anything that feels too far, too cramped, or confusing to find.

## Open question

The spec's sight check has no view angle, so NPCs would see you from behind and sneaking would only work behind cover. The grey box uses a 140° view angle (`GreyboxTestHud.viewAngle`). Set it to 360 to try the spec's rule.
