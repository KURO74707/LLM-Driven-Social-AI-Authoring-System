# Phase 3: Days 2-3, campfire, gossip, boat vote, endings

**Owner:** Codex (implementation) · **Spec and review:** Claude · **Playtest:** Emily
**Branch:** `codex/phase-3-...` from `main`
**Status:** being written. Section 1 (camera) is final and can be implemented first, on its own branch `codex/phase-3-camera`.

## 1. Camera and "watching" (final)

**Decision (Emily, 2026-12-14):** close third-person, over-the-shoulder camera. The player only sees what's in front of them. This supports deduction from partial information: NPCs behind you can slack, whisper or move without you knowing, and you only learn about it secondhand.

**Today (Phase 2):** `PlayerController.LateUpdate` is a centered chase camera 5 m behind the player, FOV 60, pitch -10° to 68° (almost top-down at the top). "Watched" in `PerceptionService.Watched` is a 360° check (20 m + line of sight), so NPCs behind the player still count as watched.

### Changes

1. **Over-the-shoulder rig** in `PlayerController` (or a new `ShoulderCamera` component):
   - Pivot at head height (1.6 m), offset 0.5 m to the right, 2.2 m behind. FOV 55-60.
   - Pitch clamp -25° to 40°. No zoom-out beyond 2.5 m and no top-down angle.
   - Keep the existing sphere-cast pull-in against `Occluder` so walls don't block the view.
   - Optional: hold right mouse to swap shoulders.
   - All numbers in `IslandTuning` (Core), not literals.
2. **"Watching" = on screen.** Replace `PerceptionService.Watched` with a call to `Perception.PlayerWatches(viewport.x, viewport.y, viewport.z, distance, lineOfSight, tuning)`, where `viewport = camera.WorldToViewportPoint(npc head)` and the line-of-sight check runs from the **camera** position to the NPC head. This is already in Core with tests.
3. **No information leaks from behind.** Speech bubbles and name labels of NPCs that aren't on screen stay hidden. Their replies still go to the app chat only if the player could hear them (`WitnessesOf` already handles earshot). No minimap, no vision cone, no "X stopped working" notification.
4. **Interaction targeting** (E and F) uses the NPC nearest the screen center within reach, not just "in front of the player capsule".

### Acceptance

- [ ] Camera sits over the right shoulder; it can't be pitched to a top-down view.
- [ ] Turn your back on the crate while NPCs push: low-respect NPCs slack within ~2 s even though they're only 3 m away. Turn around: they resume.
- [ ] An NPC standing behind a rock that's in the middle of the screen is not watched.
- [ ] Speech bubbles behind you aren't visible; the line still appears in the app if you were in earshot.
- [ ] EditMode tests pass (43+).

## 2. Days 2-3

Split into two specs: [phase-3-day2.md](phase-3-day2.md) (evening campfire, gossip, Day 2, run ledger) and `phase-3-day3.md` (Day 3, vote, endings, fact receipt).
