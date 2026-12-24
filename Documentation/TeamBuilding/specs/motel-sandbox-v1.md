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

## Why you stay out: the crate at your door (Dec 21)
Bram has already dragged the crate from room 4 to just in front of **room 3, your room**. Alone he shoves it a few cm
and it settles back while he catches his breath, so it never gets anywhere. Two pushers (you count as one) move it slowly
in bursts with pauses; three push steadily and reach the pit well before sunset. Once it has moved ~1.4 m your door is
clear and you are free to turn in (it doesn't have to reach the pit). Tuning: `CratePushSpeedOne/Two/More`,
`PushBurstOne/Two`, `PushCycle`, `DoorClearDistance`.

## Hints that something is in the crate (nothing says "body")
- Flies circling the lid; a "sweet and rotten" smell line the first time you get close.
- A `*thud*` from inside when the pushers stop; a dark drip trail on the ground as it moves.
- Visible models: bent, mismatched (silver and rusty) nails hammered in crooked; a crooked handwritten label
  "MAE - TOWER PARTS".
- Clues (E): crate nails (closed in a hurry), crate label (loopy capitals, slanted R), loose nails by room 4 (same mix),
  guest log (Rook's own signature: same slanted R), Otto's pickup (engine cold: he didn't drive to town, no key ring).
- NPC knowledge: Mae's tower parts came last week and are unpacked, she expects no crate; Bram jokes it's heavier than
  any machine parts he's moved. Otto's "crate_smell" clue was removed (too obvious).

## Rules (Core: `Scripts/Core/Sandbox`)
- Crate: see above (1 pusher rocks it in place, 2 slow bursts, 3 steady). Help comes from Will >= 60 (Bram always helps). Rook never helps.
- Anger 55 argue, 75 shove, 85 sabotage (kick the crate back; 3 kicks split it open and Otto shows).
- LLM returns strict JSON (reply, trust/anger/help deltas, admits_secret, gives_number). Deltas are clamped; secrets are
  only shareable when trust or found clues allow, so the LLM never decides facts.
- Replies and player lines are capped at 2 lines. NPCs talk to each other about every 30 s.
- At 93% of the evening Mae pours; 30 s later it is full night.

## NPCs who come up to you (Dec 23)

NPCs sometimes walk over on their own and say one line. Only one at a time, with a 40 s cooldown, and never while you are typing, on the phone, or have talked to someone in the last 8 s. Answer them (Enter or a text) or walk away; walking off (more than 6 m, or 14 s of silence) costs 4 trust and a little anger.

| Who | Trigger | Line (escalates) |
|---|---|---|
| Mae | you stand within 1.9 m of the pit centre | "Careful, that edge is soft." then sharper each time, with growing anger |
| Rook | you inspect the crate nails or crate label while he is within 25 m | "Looking for something, friend?" |
| Juno | 20 to 45 s after you talk with Rook out of her earshot (whisper, text, or she was over 8 m away) | "So. What was Rook telling you?" |

Each NPC also remembers the moment, so the LLM can follow up. Code: `MotelSandboxGame.Approach.cs`, `MotelNpc.Approach()`.

## Harder crate (Dec 23)

- **The lot needs three.** Two pushers can shift the crate off room 3's door (1.4 m), but after that two only rock it like one, so it goes nowhere. Bram says they need one more. Three roll it steadily to the pit. Tuning: `LotNeedsThree`.
- **Helpers don't stay for free.** After 40 s of pushing (`HelperStamina`) a helper stops with a line. Bram rests 14 s and goes back by himself. Anyone else drops to Will 45 (below the 60 needed) and wanders off; a friendly ask (help_change > 0, no trust loss, no anger) brings them back at Will 65. A helper whose anger at you or at Bram reaches 55 walks off.

## Conversations hold the NPC (Dec 23)

Opening the chat near someone makes them your conversation partner. They stay put while you type and while they think, then wait 10 s (`talkHoldSeconds`) after replying. Start typing again inside that window and they keep waiting; otherwise they go back to what they were doing. Walking more than 9 m away ends it. While the conversation lasts, your lines go to the same person even if they drift off-centre. Code: `MotelSandboxGame.Conversation.cs`.

## No repeated lines (Dec 23)

An NPC's reply may not repeat any of its own last 4 lines (`SandboxText.IsRepeat`: same words, or 55%+ of the content words of a recent line, at least 3 shared; filler words like "the", "it" ignored). A repeat is sent back to the model once with the repeated line named; if the second try still repeats, the model's scores are kept and the words are swapped for an unused offline line. The offline lines skip recent ones too, and the hide-a-secret prompt asks for fresh deflections.

## Blender props (Dec 23)

The builder swaps a grey placeholder for its Blender model when the FBX is under `Assets/TeamBuilding/Art/<Prop>/` (kept on Emily's laptop, not in git); without it the grey placeholder stays. In so far: wood crate, vending machine, cement mixer (Mae's card on it is the clue), traffic cones, concrete bags, wood planks, dirt piles. Solid props are marked Not Walkable on the NavMesh. Keep the pit's north-north-east side clear: the crate comes in from there.

**Pit walkway.** The plank walkway lies across the pit where the crate drops. When the crate is 2.2 m from the pit, Mae calls out and the walkway slides aside to the ground south of the pit (`MotelPitWalkway`).

## Ground paint (Dec 24)

Emily wanted to mix water into the pavement to hide the repeating tiles. **Team Building > Motel Sandbox > Ground Paint** opens a brush: tick Painting, then drag in the Scene view (Shift+drag erases). It has three layers: Wet (darker and glossier), Puddle (water texture, mirror-smooth and flat) and Grime (darker tint). You can set the brush size, strength and soft edge. "Add random variation" scatters wet patches and grime in one click.

The brush paints a world-space mask (`Art/GroundPaint/GroundPaintMask.png`, 1024², covering x -20..20 and z -18..14) that the `TeamBuilding/Ground Paint` shader reads. Because it doesn't depend on tile vertices, paint is smooth on low-poly tiles and carries across tile joins. The builder puts the ground, sidewalk and road pieces on `MotelGround_Paint.mat` and never overwrites the material or the mask, so painting survives rebuilds.

## Room 4 left ajar (Dec 24)

Emily felt the smashed door was too obvious. Room 4's door now stands about 26° open, leaving about 10 cm of clear view past the 25 cm wall, on its west hinge at about (6.1, 0.12, 8). Room 4 itself (x 4..8, z 8..12) is hollow, and an invisible collider across the doorway stops anyone walking in.

Through the gap the player glimpses the aftermath of a fight: pillows on the floor, drawers out, a chair on its side, and something broken by the dresser. The only light is the bedside lamp, which is on the nightstand at (6.72, 1.045, 11.5) with its shade knocked crooked, and is still on. The lamp mesh casts no shadow. It's a warm point light, range 4 m, with soft shadows, so its light only leaks out through the gap.

The grey placeholders and the dark lining step aside when the Room4 kit from layout_rooms.json is in (pieces Room4_*, door AjarDoor_*, open wall Wall_DoorOpen_2m), but the lamp light stays. The clue text and Rook's cover story now describe a door that isn't quite shut.
