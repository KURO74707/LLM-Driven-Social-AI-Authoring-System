# AGENTS.md

Shared rules for every coding agent on this repo (Codex, Claude) and for humans. Read this before changing anything.

## The project

**Team Building** is a dark-humor social detective game. The player is the acting team lead of 5 coworkers stranded on an island after their manager died in a trust fall. NPCs are driven by an LLM, but the truth of the mystery is authored in code and data, so it is always solvable.

- Design doc (source of truth for game design): "Team Building: design doc" Claude Doc, linked from `Documentation/TeamBuilding/README.md`.
- Phase specs (source of truth for implementation): `Documentation/TeamBuilding/specs/`.
- System overview: `Assets/TeamBuilding/README.md`.

## Roles

| Who | Does |
| --- | --- |
| Emily | Owns the game. Playtests every phase, approves merges. |
| Claude | Writes phase specs, structure and acceptance tests; reviews every PR against the spec and design doc. |
| Codex | Implements specs on its own branch on Emily's machine (it can run Unity), fixes bugs, opens PRs. |

If a spec is ambiguous or wrong, don't guess silently: implement the most reasonable reading, and list the question under **Spec questions** in the PR description.

## Design decisions that affect code

- **Camera: close third-person, over the shoulder** (decided 2026-12-14). The player only sees what's in front of them, which supports deduction from partial information. Never add a top-down or free camera to gameplay scenes (an orthographic shot for documentation is fine).
- **Talking out loud = bottom-left chat box; texting = phone** (decided 2026-12-14). Spoken lines, replies the player can hear and muffled speech go in the chat box (`ProximityChat`, `ProximityChatLog`); group chat, DMs, evidence and notes stay in the company app. You talk to whoever is at the centre of the screen; the UI only ever names listeners who are on screen. Spec: `Documentation/TeamBuilding/specs/proximity-chat.md`.
- **"The player is watching" means on screen**: `Perception.PlayerWatches` (in camera view, in range, line of sight). NPCs behind the player are unwatched and may slack or whisper. Don't show a vision cone or any UI that reveals what's happening behind the player.
- **Art style: low-res pixel look in a muted olive palette** (decided 2026-12-14). 3D rendered to a ~480x270 point-filtered RenderTexture, a full-screen palette + dither pass, one banded toon shader, olive distance fog; UI stays full resolution. Spec: `Documentation/TeamBuilding/specs/art-pixel-look.md`. Use viewport coordinates, not screen pixels, for world/screen conversions.

## Environment

- **Unity 6000.6.4f1.** Don't upgrade packages or the editor in a feature PR.
- **Input System only** (`activeInputHandler: 1`). Use `UnityEngine.InputSystem` (`Keyboard.current`, `Mouse.current`, or Input Actions). `UnityEngine.Input.*` throws at runtime.
- **LLM:** local LM Studio, model `zai-org/glm-4.6v-flash`, via `LLMClient` (`Assets/Scenes/Cai_W08/Scripts/LLMClient.cs`). It is small and slow, so:
  - Every request uses a strict JSON schema (`response_format`). Never parse free text.
  - Keep prompts short and concrete. No chain-of-thought requests.
  - At most 1 Director call + 2 NPC reply calls per player event.
  - Code decides consequences (values, facts, allowed actions); the LLM only scores and phrases. Never let the LLM decide the truth, invent clues, or choose an action code didn't allow.
  - `LLMClient` handles one request at a time; chain requests in callbacks.
- **Newtonsoft.Json** is available (`com.unity.nuget.newtonsoft-json`).

## Code layout

All new game code lives under `Assets/TeamBuilding/`. Leave `Assets/Scenes/Cai_W08`, `Hu_W08`, `Both`, `FurtherDevelopment` working; copy or adapt from them, don't break them.

| Folder | Assembly | Rules |
| --- | --- | --- |
| `Scripts/Core` | `TeamBuilding.Core` (`noEngineReferences: true`) | Pure C# game logic and rules. No `UnityEngine`. Everything here must be unit-testable. Namespace `TeamBuilding.Social` (or a sub-namespace). |
| `Scripts/Runtime` | Assembly-CSharp (no asmdef) | MonoBehaviours, ScriptableObjects, UI. Thin: read input, call Core, move things. Can use `LLMClient`, `NPCResponse`. |
| `Scripts/Editor` | Assembly-CSharp-Editor | Menus, inspectors, generators. |
| `Tests/EditMode` | `TeamBuilding.Core.Tests` | NUnit tests for Core. Required for every Core change. |
| `Tests/PlayMode` | `TeamBuilding.PlayMode.Tests` (create when first needed) | Scene-level tests where practical. |
| `Cast/`, `Data/` | assets | ScriptableObject data (NPCs, clues, jobs). |
| `Scenes/` | assets | Game scenes. |

Conventions:
- Put tunable numbers in `SocialTuning` (or a sibling tuning class in Core), not as magic numbers in MonoBehaviours. Designers tune in the Inspector.
- Authored content (NPCs, facts, clues, jobs, endings) is data in ScriptableObjects, not hard-coded in MonoBehaviours.
- IDs are lowercase snake_case strings (`morgan`, `c2_gregs_phone`, `m2_priya_pulled_aside`). The player id is `player`.
- Log with a bracketed tag: `[SOCIAL DIRECTOR]`, `[JOB]`, `[EVIDENCE]`.
- No new third-party packages without asking Emily.

## Design and engine skills

`.claude/skills/` holds installed community skills for game design and Unity work, next to our own `review-phase-pr`. Claude Code loads them automatically. Codex: when a task matches one, open its `SKILL.md` and follow it.

- Design: `game-design-theory` (MDA, player types, flow, rewards), `level-design`, `game-feel`, `game-ui-ux`, `camera-systems`, `survival-crafting`.
- NPCs and talk: `game-ai`, `ai-behavior-trees-utility-ai`, `dialogue-systems`.
- Unity: `unity-csharp-scripting`, `unity-input-system`, `unity-physics`, `unity-navmesh`, `unity-animation`, `unity-scriptableobjects`, and others named `unity-*`.

Where a skill disagrees with this file or a spec, this file and the spec win. Sources and licenses are in `.claude/skills/THIRD-PARTY-SKILLS.md`.

## Git

- Never commit to `main` directly. One branch per phase or fix: `codex/<phase>-<topic>` for Codex, `claude/<topic>` for Claude.
- Open a PR into `main`. The PR description must have: **Summary**, **How to test** (steps in the Editor), **Acceptance checklist** (copied from the spec, each ticked or explained), **Spec questions**, and **Screenshots/GIF** for anything visual.
- **Commit `.meta` files** for every new asset, script and folder. Commit scenes you create. Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`.
- Keep PRs to one phase. Small follow-up fixes go on the same branch while the PR is open.
- Before opening a PR: project compiles with zero errors, all EditMode tests pass in the Test Runner, and the phase's manual acceptance steps were run once.

## Review

Claude reviews every PR against the phase spec, the design doc and this file, and comments on GitHub. Expect checks for: spec coverage, Core/Runtime separation, tests for new rules, prompt and schema size, the LLM never deciding facts or actions, Input System usage, and `.meta` files. Address comments on the same branch.
