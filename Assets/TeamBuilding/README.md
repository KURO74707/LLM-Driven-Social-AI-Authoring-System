# Team Building: social systems

Week 1 of the design doc: the data model and rules behind the NPCs, and a multi-NPC Director.

## Layout

| Folder | Assembly | What's in it |
| --- | --- | --- |
| `Scripts/Core` | `TeamBuilding.Core` (pure C#, no UnityEngine) | Relationship values, NPC definitions and fact sheets, social rules, fact gates, Director protocol, NPC prompt builder, the design-doc cast |
| `Scripts/Runtime` | Assembly-CSharp | `NpcDefinitionAsset` (Inspector authoring), `SocialDirector` (LLM calls), `SocialSandboxPanel` (live graph + test console) |
| `Scripts/Editor` | Assembly-CSharp-Editor | **Team Building > Create Sample Cast Assets** menu |
| `Tests/EditMode` | `TeamBuilding.Core.Tests` | 24 NUnit tests for the rules, gates and Director parsing |

## Try it

1. **Team Building > Create Sample Cast Assets** creates Morgan, Sam, Alex, Priya and Jordan in `Assets/TeamBuilding/Cast`.
2. In an empty scene, add a GameObject with `LLMClient` (same LM Studio settings as the Cai_W10 scene). Set **Max Response Tokens to about 800**: the Director scores every witness in one response.
3. On another GameObject, add `SocialDirector` and `SocialSandboxPanel`. Drag the four core cast assets into **Cast** (add Jordan for the 5-NPC version).
4. Press Play. Type a line of at most 15 words, pick who you're talking to and who is in earshot, and press **Say**. The bars flash when values change; the Director's reasons and each NPC reply appear in the log. **F1** hides the panel.
5. Run the tests in **Window > General > Test Runner > EditMode**.

## How one event flows

1. The player says a line (15 words max) or acts: work alongside, lead from the back, give food, shove, step between, show evidence.
2. One Director call scores Trust, Respect, Fear and Anger deltas for every NPC in earshot (toward the actor and toward the target), reports hot buttons, and picks up to 2 responders. The addressed NPC always answers first.
3. Code scales deltas by traits (courage turns fear into anger, pride doubles public humiliation and praise, agreeableness softens anger) and applies them.
4. `FactGate` decides what each responder may say about Greg's death: truthful facts, anger blurts (hot button + high anger), or a fear lie when only fear opened the route. Only those lines reach the NPC's prompt, so the model can't leak the solution.
5. Each responder replies in one short sentence with an `action_type` (push, avoid, attack, idle, null).

**Run evening** applies fear decay (fear above 40 turns into anger) and status spread (higher-status NPCs pull others' opinions of the player).

All tuning numbers live in `SocialTuning` and are editable on the `SocialDirector` component.
