---
name: review-phase-pr
description: Review a Codex (or any) PR on this repo against its phase spec, the design doc and AGENTS.md, then leave GitHub review comments.
---

# Review a phase PR

1. Read `AGENTS.md`, the phase spec named in the PR (`Documentation/TeamBuilding/specs/`), and the PR description.
2. Fetch the PR head branch locally. List changed files and check `.meta` files exist for every new asset, script and folder, and that no `Library/`, `Temp/` or `UserSettings/` files are committed.
3. **Spec coverage:** go through every deliverable and acceptance item. For each, find the code or say it's missing. Note items the PR description ticks without evidence.
4. **Architecture:**
   - Game rules live in `Scripts/Core` (no `UnityEngine`) with EditMode tests. Flag rules, thresholds or NPC ids hard-coded in MonoBehaviours.
   - Every `SocialEvent` gets witnesses from `PerceptionService`, never a hard-coded list.
   - The LLM never decides facts, clues or actions: replies only choose from `ActionPolicy.Allowed`, and NPC prompts only contain `FactGate` lines.
   - Prompts and schemas stay small and strict (local glm-4.6v-flash). At most 1 Director + 2 reply calls per event.
   - Input System only; no `UnityEngine.Input`.
5. **Run what you can:** compile and run Core tests outside Unity (dotnet 8 + NUnit, Newtonsoft 13, compiling `Scripts/Core` and `Tests/EditMode`). Compile Runtime against the `UnityEngine.Modules` NuGet reference assemblies with stubs for `ChatMessage` and InputSystem types. Say plainly that Unity itself was not run.
6. **Comment:** one review on GitHub. Inline comments for concrete problems, each with the fix. Mark blocking vs optional. Summarize: what's solid, blocking issues, optional suggestions, acceptance items Emily should verify in the playtest. End with the footer the session requires.
7. Tell Emily in the thread: the verdict in one line, the blocking issues, and what to playtest.
