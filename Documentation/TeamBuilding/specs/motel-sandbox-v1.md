# Motel sandbox: prototype v1

One long evening at a roadside motel. Owner Otto is dead in the crate outside room 4. Bram is trying to push it into the
pipe-repair pit before Mae pours concrete at the end of dusk. Every NPC hides one piece of the story.

## Build and play
1. Menu **Team Building > Motel Sandbox > Build Motel Sandbox (v1 playable)** -> `Assets/TeamBuilding/Scenes/Motel_Sandbox.unity`
   (environment from the blockout builder, baked NavMesh, 4 NPC capsules, crate, clues, LLM client, game).
2. Start LM Studio with `zai-org/glm-4.6v-flash` on port 1235 (fallback 1234). Without it, NPCs use short "(offline)" lines.
3. Play.

| Key | Action |
| --- | --- |
| Mouse | Look (over-the-shoulder, RE4 style) |
| WASD / Shift / Ctrl | Move / jog / crouch |
| Enter | Talk aloud (everyone within ~8 m hears; 8-14 m hears it muffled; farther sees "...") |
| Shift+Enter | Whisper (~1.8 m) |
| Tab (or P) | Phone: Messages (text anyone whose number you have: Juno at start, Mae from her card, Bram when he trusts you, Rook by leverage) and Notes (goal, clues, secrets) |
| E | Inspect a clue; hold E behind the crate to push |
| F1 | Debug panel (secrets show "?" until found) |
| F9 | Reset the evening |

## Opening: the check-in
You arrive last in line at the front desk. Rook is ahead of you, arguing with Juno about rent. When it's your turn,
the room keys turn out to be on Otto's key ring and Otto isn't answering, so Juno goes looking for them (room 4, the
shed, Otto's pickup). That gives you time to look around. Bram secretly has the keys (secret `bram_keys`): get him to
admit it and tell Juno to check in (and set Juno against Bram). Otherwise Juno gives up after 7 minutes and gives you
room 3. NPCs who are angry at you don't follow you; they snap at you or shove you when you come close.

## Rules (Core: `Scripts/Core/Sandbox`)
- Crate needs 2+ pushers. Help comes from Will >= 60 (Bram always helps). Rook never helps.
- Anger 55 argue, 75 shove, 85 sabotage (kick the crate back; 3 kicks split it open and Otto shows).
- LLM returns strict JSON (reply, trust/anger/help deltas, admits_secret, gives_number). Deltas are clamped; secrets are
  only shareable when trust or found clues allow, so the LLM never decides facts.
- Replies and player lines are capped at 2 lines. NPCs talk to each other about every 30 s.
- At 93% of the evening Mae pours; 30 s later it is full night.
