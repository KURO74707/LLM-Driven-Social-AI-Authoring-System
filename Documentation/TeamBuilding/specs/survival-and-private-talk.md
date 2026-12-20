# Survival, overheard talks and private talks

**Owner:** Claude (Core + tests, done) · Codex (Unity side) · **Spec and review:** Claude · **Playtest:** Emily
**Status:** approved by Emily Dec 20, 2026. **Core is done** (PR from `claude/project-thread-rshts6`): `Survival.cs`, `OverheardTalk.cs`, `PrivateTalk.cs`, new `SocialTuning` fields, 19 tests in `SurvivalAndTalkTests.cs`, plus `IslandTalkContent.cs` (all lines) with 4 tests in `IslandTalkContentTests.cs`, plus firewood and key items (`KeyItems.cs`) with 9 tests in `FirewoodAndKeyItemTests.cs`. Codex builds the Unity side.
**Branch:** `codex/survival-and-talk`, from `claude/project-thread-kwdbm6` after the Core PR merges. PR into that branch.
**Read first:** `AGENTS.md`, `specs/proximity-chat.md`, `specs/phase-3-day2.md`.

## Why

Emily, Dec 17-18: the island stays, but the game needs more action and more "real" conversation.

1. **Survival:** everyone has to gather food, water and materials to get through each day. The player collects supplies while investigating.
2. **Conversations happen without you:** NPCs talk to each other in front of the player or behind their back. You overhear them, catch fragments, or miss them.
3. **A reason to investigate:** the player stumbles on something wrong while doing survival work (the rope).
4. **Talking like the real world:** speaking out loud is heard by everyone nearby (already built). New: you can **pull someone aside** to talk privately, or **DM** them. Others may notice. If you keep pulling the same person aside, the rest get suspicious. A partner who doesn't trust you may **pass on** what you said.

Normal rules apply: all numbers in `SocialTuning`, all authored text in assets, Core stays pure C#. Code decides consequences; the LLM only phrases. **The Core APIs below exist and are tested; use them, don't rewrite them.** If you need a Core change, make it with a test and list it under Spec questions.

## Overview

| Part | Core (done) | Used on |
| --- | --- | --- |
| A. Survival loop | `Supply`, `ForageSpot`, `SupplyStash`, `DailyQuota`, `CampfireFuel`, `Rationing`, `KeyItems`, `KeyItemBag` | Day 1-3 daytime, every campfire |
| B. Overheard NPC talks | `NpcConversation`, `ConversationLine`, `Candor`, `OverheardLog` | Day 1-3 |
| C. Private talks and leaks | `PullAside`, `PrivateTalk`, `PrivateTalkLog`, `LeakReport` | Day 1-3, every campfire |
| D. The hook | content only (Day 1 beats) | Day 1 |

Suggested order for the Unity side: **C, then B, then A, then D.** C and B build on the chat box and matter on every day. A is the most new content.

Runtime also needs: `SupplyStash` and `PrivateTalkLog` and `OverheardLog` in `RunState` (they carry between days), and the stash counts on the HUD next to the quota.

---

## A. Survival loop

Keep it light. There is **one shared team stash**, and **nobody has a personal hunger bar**.

### Rules

- **4 supplies** (Emily, Dec 20; no bamboo): `Water`, `Food`, `Firewood`, `Materials` (rope, vines, fronds, scrap).
- **Forage spots** are places on the island where you hold E to gather 1 unit (`IslandTuning.ForageSeconds`, default 1.5 s). Each spot has a daily `Yield` and is empty once used up. It refills the next morning. Positions are in `Documentation/TeamBuilding/level-design/island-greybox.md` (layout v2, PR 10). Each supply has sources in different directions, so the morning split sends people far apart:

| Supply | Spots |
| --- | --- |
| Water | spring (west), rain tarps (camp, small yield), jungle stream (north) |
| Food | coconut grove (north-east), fruit trees (jungle), tide pools (south-west, low tide only), lagoon fishing (east; needs the fishing line and 2 people), wreck cans (dock; yield 4 for the whole run, `refillsDaily: false`) |
| Firewood | driftwood (south-west beach), west deadfall, jungle deadfall |
| Materials | wreck debris (south), vines (jungle), palm fronds (north beach), lookout rope (C1, Day 1 only) |

  - **Private spots** have an `OwnerId`. Taking from one is a `Search` event on the owner, perceived by sight like any search. The main one is Alex's snack stash (food, and C3 on Day 2).
  - A spot can hold a clue (`ClueId`). The player gets it the first time they gather there.
- **Morning quota:** the company app posts a daily target ("Hydration KPI: 5 units 🙂"). At sunset, each missed supply costs the leader `QuotaMissRespect` (5) and adds `QuotaMissAnger` (3) with every NPC.
- **NPCs forage too.** At the morning brief, each NPC is sent to a spot. Every NPC walks to their spot and gathers on a timer (`NpcForageSeconds`, 20 s per unit). Where people go is information, and the NPC talks (part B) happen at these spots.
  - Willingness uses the existing `JobWillingness`. A reluctant NPC gathers at half rate. An NPC who refuses wanders off.
  - **Slacking when unwatched:** an NPC only gathers while `KeepsPushing(...)` is true, exactly like the crate.
  - **Alex hoards.** Authored data, not a system: Alex brings back 1 unit fewer than he gathered per trip, and puts it in his stash. If the player sees him do it, that's a `Search`-like tell. It's a red herring that makes Alex look guilty for the wrong reason.
- **Who brought what** is tracked per actor per day (`SupplyStash.BroughtBy`), for the campfire and the receipt ("Alex brought back nothing all day").
- The stash carries between days in `RunState`.

### The fire: `CampfireFuel.Light`

The evening fire burns `CampfireFirewood` (3). Call `CampfireFuel.Light` when the player sits down, before dinner. If there's enough wood, the fire is lit and the debrief has the normal `CampfireLineBudget`. If not, it's a **cold night**: the wood isn't burned, every NPC at camp gets Anger +`ColdNightAnger` (5) and Respect −`ColdNightRespect` (3), and the debrief has `ColdNightLinePenalty` (2) fewer lines because people go to bed early. Show it: a cold night has no flames and the NPCs sit hunched further from the pit. The evening card says "No fire tonight."

### Dinner at the campfire: `Rationing.Serve`

After the fire, a small panel lists who's present with a checkbox each, plus "You". A ration costs 1 food and 1 water. Serve in the order checked, then apply:

| Case | Toward the player |
| --- | --- |
| Fed | Trust +`RationFedTrust` (3) |
| Not fed | Trust −`RationSkippedTrust` (10), Anger +`RationSkippedAnger` (15) |
| Not fed although a ration was left after serving (on purpose) | also Fear +`RationDeliberateFear` (10) |
| Every other NPC at the fire, per person starved on purpose | Fear +`RationWitnessFear` (4) (controlling food) |
| The player skipped their own ration while anyone was short | every NPC present: Respect +`RationLeaderSacrificeRespect` (8) |

Record each "not fed" and "starved on purpose" in the `RunLedger` as an NPC-facing player act ("You didn't feed Morgan.").

### Core API

```csharp
public enum Supply { Food, Water, Materials, Firewood }
public sealed class ForageSpot { Id, Supply, Yield, Noun, OwnerId?, ClueId?, RequiredItemId?, RefillsDaily; bool IsPrivate; SocialEvent ToSearchEvent(seq, actorId, witnesses) /* null if not private */ }
public sealed class SupplyStash { Count(Supply); Remaining(spot); bool Gather(spot, actorId, day, KeyItemBag items = null); Add(supply, n, actorId, day); bool TryTake(supply, n); int BroughtBy(actorId, day); NewDay() }
public sealed class DailyQuota { Food, Water, Materials, Firewood; int Target(Supply); IReadOnlyList<Supply> CheckAtSunset(stash, graph, tuning) /* applies the misses */ }
public sealed class FireResult { Lit, LineBudget, Applied }
public static class CampfireFuel { FireResult Light(stash, graph, presentNpcIds, tuning) /* applies on a cold night */ }
public sealed class RationResult { NpcId, Fed, OnPurpose, Applied }
public static class Rationing { IReadOnlyList<RationResult> Serve(graph, stash, presentNpcIds, chosenNpcIds, playerEats, tuning) /* applies */; int Rations(stash) }
```

### Tests (done, `SurvivalTests`)

1. Gathering stops at the spot's yield and refills after `NewDay`.
2. `BroughtBy` counts per actor and per day.
3. Taking from a private spot gives a `Search` event on the owner; a public spot gives null.
4. A missed quota applies Respect and Anger to every NPC, scaled by the number of misses.
5. Rations: fed NPCs gain Trust; with plenty left, an unchosen NPC is "on purpose" (Fear) and the others gain witness Fear.
6. With not enough rations, an NPC left out is not "on purpose".
7. The player skipping their ration while someone is short gives everyone Respect.
8. (`FirewoodAndKeyItemTests`) Firewood counts toward the quota; a lit fire burns wood and keeps the full debrief; a cold night doesn't burn the wood, costs Respect and Anger, and shortens the debrief.

### Key items

One-off items, not part of the quota. Each is picked up once (magenta in the grey box) and goes into the player's `KeyItemBag` (in `RunState`). Show held items as icons on the phone's Evidence page.

| Item | Where | What it does |
| --- | --- | --- |
| First-aid kit | Wrecked boat | One use. Treat an NPC (look at them, use from the phone): a `Give` event to them, witnessed by sight, scored by the Director like any gift (`KeyItems.UseFirstAidKit`). Worth most after a shove, or to someone who's hurt. |
| Fishing line | Fisherman's hut (far north-west) | Kept, not used up. The lagoon fishing spot can only be gathered while the player holds it (`ForageSpot.RequiredItemId`); it needs 2 bodies like a job (the player + one NPC, or 2 NPCs the player has sent there). Best food yield on the island. |
| Flare gun | Fisherman's hut | One cartridge (`KeyItems.FireFlare`). Fired while the Day 3 ship is in sight, the ship stops for the group even if the SOS sign is unfinished. Fired any other time (at the Day 2 plane, in a panic), it's wasted. Every NPC on the island sees it go up. Day 3 spec uses the result. |
| Radio battery | Alex's snack stash, with C3 | Found when the player gathers from or searches the stash (a `Search` on Alex). It is also **evidence** (`KeyItem.Evidence`, showable like a clue): Alex hid the emergency radio's battery, so he didn't want rescue yet. Put back in the camp radio (`KeyItems.InstallRadioBattery`, culprit `alex`): rescue is called, so the Day 3 ship arrives at the start of Day 3 instead of mid-day. Every NPC gains Respect +`RadioRescueRespect` (5); Alex gains Fear +`RadioCulpritFear` (10) instead. |

The radio itself is in the Day 1 supply crate (the backup hook in part D: "missing its battery pack"). Hauling the crate to camp puts the radio there.

```csharp
public sealed class KeyItem { Id, DisplayName, Description, SpotId, ClueInfo Evidence? }
public sealed class KeyItemBag { Held; Has(id); WasUsed(id); bool Add(id); bool TryUse(id) }
public static class KeyItems {
    FirstAidKit, FishingLine, FlareGun, RadioBattery; IReadOnlyList<KeyItem> All(); KeyItem Get(id)
    SocialEvent UseFirstAidKit(bag, seq, playerId, targetId, witnesses)   // null without the kit
    bool? FireFlare(bag, shipInSight)                                      // true = ship stops, false = wasted, null = no flare
    bool InstallRadioBattery(bag, graph, culpritId, tuning)                // applies
}
```

Tests (done, `FirewoodAndKeyItemTests`): lagoon fishing needs the line; items are used once and don't come back; the kit is a `Give`; the radio gives Respect and scares the culprit; the battery is showable evidence.

---

## B. Overheard NPC talks

Short **authored** conversations between two NPCs, played at a spot whether or not the player is there. The truth stays authored. These are not LLM chatter.

### Rules

- A conversation has an id, a day, 2 speakers, a spot, a trigger (milestone or seconds into the day, like `StoryBeat`), and 3-6 lines. Each line has a speaker, the text, an optional **cover line**, and an optional **fact id**.
- Speakers walk to the spot first. Lines play every `ConversationLineSeconds` (3 s). Each line goes to the chat box through `ProximityChatLog.Heard(speaker, other, text, distance, now)`. That gives clear, muffled or nothing by distance, which already exists. Bubbles only show on screen.
- **They clam up when they notice you (`Candor`).** Before each line, if the speaker can **see** the player within `CandorNoticeRadius` (10 m), and their Trust in the player is below `CandorMinTrust` (60), they say the cover line instead ("Anyway. Nice weather."). If the line has no cover line, they go quiet until the player leaves. So to hear the truth, you sneak: come from behind rocks or trees, from behind the speakers, or stand at the edge of earshot.
  - "Sees" = `Candor.SeesPlayer(angleFromFacing, distance, lineOfSight, tuning)`: line of sight from the NPC's eyes (not the camera), within sight range, and inside a `NpcViewAngle` (140°) cone centred on where the NPC faces. This answers the grey box's open question: the view cone is part of the rule. It only applies to talks; witnessing physical acts stays 360° as before.
- **Facts:** a line with a fact id, heard **clearly** and **not covered**, counts as that NPC revealing the fact (`graph.MarkRevealed(speaker, factId)`, `ledger.RecordFact`). Overhearing can unlock the same gates as being told.
- **Outcome per conversation** for the receipt: `Heard` (at least half the lines clear and none covered), `Partial`, `Covered` (they noticed you), `Missed` (nothing heard). The ending receipt lists the talks you missed ("You missed: Morgan and Priya arguing at the spring, Day 2.").
- A conversation runs once. If a speaker is busy (the player is talking to them, or they're carrying something), it waits up to 30 s, then is skipped and counts as `Missed`.

### Content (written; `IslandTalkContent`)

All lines are written (Dec 20) in `Core/IslandTalkContent.cs`; readable copy in `Documentation/TeamBuilding/dialogue-script.md`. Generate Day 1 and Day 2 assets from it like the other content (an Editor menu "Team Building/Generate talk assets"); Runtime reads the assets.

- `IslandTalkContent.Conversations(day)`: 4 talks on Day 1, 5 on Day 2 (2 of them in the Day 2 evening behind the tents). Spot ids: `spring`, `coconut_grove`, `wreck_debris`, `camp`, `log_pile`, `beach`, `tents`.
- `IslandTalkContent.PhoneBeats(day)`: DMs to the player, group chat moments and quota notifications. Day 1 gets its own `BeatScheduler`; on Day 2, run them together with `DayTwoContent.MorningBeats()` in one scheduler. New milestone: `IslandTalkContent.RopeFound` (report it when C1 is picked up).
- `IslandTalkContent.Reactions()`: one line per NPC per `ReactionTrigger`, fired with `TryFire(trigger, npcId, day, out msg)` (once per NPC, trigger and day), text through `ReactiveMessages.Fill(text, playerName, partnerName)`. Hook them up as follows:

| Trigger | When Runtime calls it | Posted as |
| --- | --- | --- |
| `SuspicionRaised` | each `SuspicionReport` from `RecordSeen` (observer; partner = the report's partner) | DM from the observer, ~5 s later |
| `StarvedOnPurpose` | each `RationResult` with `OnPurpose` | DM, after the debrief starts |
| `LeakHeard` | each listener of a campfire `LeakReport` (partner = the teller) | DM, after the evening card, before sleep |
| `PullAsideRefused` | `PullAside.Answer` returns `Refuses` | Spoken (chat box + bubble) |
| `NoticedEavesdropping` | a conversation's outcome becomes `Covered` (the speaker who noticed) | DM, 10 s after the talk ends |
| `Screenshot` | `PrivateTalkLog.Screenshot` returns a report | Group chat caption from the partner, then the quoted DM |

DM and group chat lines from reactions are `Text` events like any other, so NPCs in the group chat witness the screenshot.

### Core API

```csharp
public sealed class ConversationLine { SpeakerId, Text, CoverText?, FactId? }
public sealed class NpcConversation { Id, Day, SpeakerIds[2], SpotId, AfterMilestone?, DelaySeconds, Lines, Summary /* receipt text */ }
public static class Candor { bool SpeaksFreely(SocialGraph g, string speakerId, bool seesPlayer, float distanceToPlayer, SocialTuning t) }
public enum OverheardOutcome { Missed, Covered, Partial, Heard }
public sealed class OverheardLog {
    void Schedule(NpcConversation c)   // call when the day loads, so talks the player never came near count as missed
    FactReveal Record(NpcConversation c, int lineIndex, Audibility heard, bool covered, SocialGraph g) // returns the fact if one unlocked
    OverheardOutcome Outcome(string conversationId)
    IReadOnlyList<NpcConversation> Missed(int day)
}
```

### Tests (done, `OverheardTests`)

1. A speaker who sees the player within `CandorNoticeRadius` with low Trust doesn't speak freely; with high Trust, or not seeing the player, they do.
2. A fact line heard clearly and uncovered marks the fact revealed; muffled or covered doesn't.
3. Outcomes: all clear means `Heard`, any covered means `Covered`, some muffled means `Partial`, nothing means `Missed`.
4. `Missed(day)` lists only that day's missed talks.

---

## C. Private talks and leaks

### How the player talks privately

| Way | How | Who hears | Who notices |
| --- | --- | --- | --- |
| Out loud (exists) | Chat box, Enter | Everyone in earshot (8 m clear, 14 m muffled) | Everyone who hears |
| **Pull aside** (new) | Look at an NPC within 3 m, press **G** ("Pull aside"). If they agree, they follow you; talk once you're `PrivateTalkMinDistance` (12 m) from everyone else. | Only NPCs within `WhisperRadius` (3 m). Private lines are whispered. | Anyone who **sees** the two of you together during the talk |
| DM (exists in the phone) | Company app, DM thread | Only the partner | Nobody, unless the partner leaks it |

### Pull aside

- **Will they come? (`PullAside.Answer`)**
  - `Willing` if Trust ≥ `PullAsideMinTrust` (45) or Respect ≥ `PullAsideMinRespect` (55).
  - `Compelled` if Fear ≥ `PullAsideMinFear` (50). They come, but nervous; fear lies still apply.
  - Otherwise `Refuses` ("Whatever it is, say it here."). A refusal is said out loud, so everyone nearby hears it.
- While pulled aside: the partner follows at 1.5 m. The chat box shows **"Private with Sam ▸"** and lines use `WhisperRadius` for hearing instead of `HearingRadius`. Muffled whispers reach 1.5× that radius. Everything else (line budget, word limit, Director, `FactGate`, showing evidence) works as normal.
- It ends when the player presses G again, walks more than 6 m from the partner, or after `PrivateTalkMaxLines` (4) lines. The partner walks back to what they were doing.

### Being noticed

- During a private talk, every NPC who **sees** the pair (`Perception.CanSee`, from the NPC) is recorded as a sighting: *observer saw the player alone with partner*. One sighting per observer per talk.
- **Suspicion (`PrivateTalkLog.RecordSeen`):** once an observer has seen the player alone with the **same** partner `PrivateSuspicionThreshold` (2) times, each further sighting (including that one) applies:
  - observer → player: Trust −`PrivateSuspicionTrust` (6), Anger +`PrivateSuspicionAnger` (4)
  - observer → partner: Trust −`PrivateSuspicionPartnerTrust` (5) ("what are those two planning?")
  - a `RunLedger` NPC act: "Morgan noticed you keep talking to Sam alone."
- The observer may bring it up: add one line to their Director context next time they reply ("You've seen the player whisper with Sam twice."). Don't hard-code a reaction.

### Leaks

- **When a talk ends** (pull-aside or a DM thread at the end of the day), check the partner. They will **leak** if Trust < `LeakMaxTrust` (35) or Anger ≥ `LeakMinAnger` (70).
- **At the next campfire**, after gossip (`Campfire.RunEvening`), each pending leak runs once:
  - **Listener:** an NPC the player **named** in the private talk, if present (most dramatic). Otherwise the present NPC the partner trusts most.
  - **Effect on the listener toward the player:** Trust −`LeakTrust` (8). It doubles if the listener was named. "You talk about me behind my back?"
  - **Evidence travels:** every clue the player showed in that private talk counts as shown to the listener (`MarkEvidenceShown`). If it was Greg's phone, the listener learns the player's secret too (`MarkKnowsPlayerSecret`). This is the big risk of confiding in the wrong person.
  - Debrief line in the chat box: "Sam tells Morgan what you said in private: "…"" (quote the player's most recent line from that talk, cut to 15 words).
- **The screenshot (DMs only).** If the partner's Anger ≥ `LeakToGroupMinAnger` (85), they post the DM to the group chat instead ("📸 lol look what Riley sent me"). Every NPC becomes a listener. This happens right away, not at the campfire.
- Each talk leaks at most once. Record each leak in the ledger, so it shows on the ending receipt.

### Core API

```csharp
public enum PullAsideAnswer { Refuses, Willing, Compelled }
public static class PullAside { PullAsideAnswer Answer(RelationshipValues towardPlayer, SocialTuning t) }
public enum PrivateChannel { InPerson, Dm }
public sealed class PrivateTalk { Id, PartnerId, Day, Channel; PlayerLines; ShownClueIds; Ended; WillLeak; Leaked; AddPlayerLine(text); AddShownClue(clueId) }
public sealed class SuspicionReport { ObserverId, PartnerId, Sightings }
public sealed class LeakReport { TalkId, TellerId, ListenerIds, ListenerNamed, Quote, ToGroupChat, SpreadClueIds }
public sealed class PrivateTalkLog {
    IReadOnlyList<PrivateTalk> Talks
    PrivateTalk Begin(string partnerId, int day, PrivateChannel channel)
    void End(PrivateTalk talk, SocialGraph g, SocialTuning t)                         // decides WillLeak
    IReadOnlyList<SuspicionReport> RecordSeen(PrivateTalk talk, IEnumerable<string> observerIds, SocialGraph g, SocialTuning t) // applies
    int Sightings(string observerId, string partnerId)
    IReadOnlyList<LeakReport> SpreadLeaks(SocialGraph g, IEnumerable<string> presentNpcIds, IEnumerable<ClueInfo> clueCatalog, SocialTuning t) // campfire; applies
    LeakReport Screenshot(PrivateTalk dm, SocialGraph g, IEnumerable<ClueInfo> clueCatalog, SocialTuning t) // null unless the partner is angry enough
}
```

Naming detection (`PrivateTalkLog.Names`): a player line names an NPC if it contains their `DisplayName` or id as a whole word, case-insensitive.

DMs: open one `PrivateTalk` (channel `Dm`) per NPC per day the first time the player DMs them; add each player DM with `AddPlayerLine`; call `Screenshot` after every player DM; `End` all of the day's DM talks at sunset.

### Tests (done, `PrivateTalkTests`)

1. `PullAside.Answer` gives Willing, Compelled or Refuses at the thresholds.
2. The first sighting does nothing; reaching the threshold applies to the observer (toward the player and toward the partner); a different partner has its own count.
3. The same observer seen twice in one talk counts once.
4. A trusting partner doesn't leak; low Trust or high Anger does.
5. The leak goes to the named NPC if present, otherwise to whoever the partner trusts most; a named listener takes double.
6. Evidence shown privately counts as shown to the listener; Greg's phone also spreads the player's secret.
7. A talk leaks once only.
8. Screenshot: only DMs, only at `LeakToGroupMinAnger`; every NPC is affected.

---

## D. The hook: why the player starts investigating

Tie it to survival, so the player finds it by doing the work and not because a quest marker points at it. Day 1 is already built, so this is a content change to the Day 1 assets, not new systems.

1. **Day 1 morning quota includes "Materials: rope for the shelter".** Morgan's brief: "The trust fall rope is still up at the lookout. Someone go get it."
2. The cliff lookout becomes a forage spot (`lookout_rope`, materials, yield 1) holding **C1**. Gathering it gives the rope and the clue together. The notification reads: "This rope didn't snap. It's been cut halfway through."
3. If the player never goes, an NPC is sent there in the afternoon and comes back with "half a rope". Then C1 sits in the stash and the player can inspect it there. The hook is never missable.
4. **Backup oddities** that point the same way (pick any; all are authored beats):
   - The emergency radio in the supply crate is missing its battery pack (the crate already exists on Day 1). Someone doesn't want rescue yet.
   - Greg's phone, once found, gets one more message after he died: "Audit moved to Monday. Bring receipts. – Finance".

---

## New tuning (`SocialTuning` unless noted)

| Name | Default | Part |
| --- | --- | --- |
| `QuotaMissRespect` / `QuotaMissAnger` | 5 / 3 | A |
| `RationFedTrust` | 3 | A |
| `RationSkippedTrust` / `RationSkippedAnger` | 10 / 15 | A |
| `RationDeliberateFear` / `RationWitnessFear` | 10 / 4 | A |
| `RationLeaderSacrificeRespect` | 8 | A |
| `NpcForageSeconds` | 20 | A |
| `CampfireFirewood` | 3 | A |
| `ColdNightAnger` / `ColdNightRespect` / `ColdNightLinePenalty` | 5 / 3 / 2 | A |
| `RadioRescueRespect` / `RadioCulpritFear` | 5 / 10 | A (key items) |
| `IslandTuning.ForageSeconds` | 1.5 | A |
| `ConversationLineSeconds` | 3 | B |
| `CandorNoticeRadius` / `CandorMinTrust` | 10 / 60 | B |
| `NpcViewAngle` | 140 | B |
| `PullAsideMinTrust` / `PullAsideMinRespect` / `PullAsideMinFear` | 45 / 55 / 50 | C |
| `WhisperRadius` | 3 | C |
| `PrivateTalkMinDistance` / `PrivateTalkMaxLines` | 12 / 4 | C |
| `PrivateSuspicionThreshold` | 2 | C |
| `PrivateSuspicionTrust` / `PrivateSuspicionAnger` / `PrivateSuspicionPartnerTrust` | 6 / 4 / 5 | C |
| `LeakMaxTrust` / `LeakMinAnger` / `LeakToGroupMinAnger` | 35 / 70 / 85 | C |
| `LeakTrust` | 8 | C |

## Changes to existing specs

- **`phase-3-day2.md`:** updated Dec 20 (see its "Survival and talk" section).
- **Day 3 (`phase-3-day3.md`, written Dec 20):** the receipt adds talks you missed, who you fed, and leaks; the flare, radio and SOS sign decide whether the ship stops.
- **Day 1 (`phase-day1-update.md`, written Dec 20):** quota, the rope hook as a forage spot, Day 1 talks and phone, and the Day 1 campfire.
- **`proximity-chat.md`:** its "Out of scope" list (NPC-to-NPC talks, whispering) is now covered by this spec.
- **Design doc:** updated Dec 20 (core loop, player actions, days table, C1 hook, new sections Survival, NPC talks you can overhear, Private talks and leaks).

## Acceptance (manual, run once in the Editor)

1. Day 1: the morning quota shows in the app. Gathering at the spring 3 times adds 3 water; the 4th says it's empty.
2. Going for the rope at the lookout gives the rope and C1 together, with the "cut halfway" notification.
3. Stand behind a rock 6 m from the spring while Priya and Morgan talk: you hear the real lines, and Morgan's fact shows as revealed in F1. Walk up in plain view: they switch to cover lines.
4. Pull Sam aside (G) with Trust 60: Sam follows. With Trust 20, Respect 20 and Fear 10: Sam refuses out loud.
5. Pull Sam aside twice in view of Morgan: after the second, F1 shows Morgan's Trust in the player and in Sam dropping.
6. Show Greg's phone to Sam privately while Sam's Trust is 20. At the campfire, Sam leaks it to the person they trust most, and that person now knows the player's secret.
7. Make Morgan's Anger 90, then DM Morgan: Morgan posts it to the group chat.
8. At dinner, leave Morgan out with rations to spare: Morgan's Fear and Anger rise, and the others gain a little Fear. Skip your own ration while short: everyone gains Respect.
9. Miss the water quota: every NPC loses Respect at sunset.
10. Sit at the fire with 2 firewood: a cold night, 3 debrief lines, NPC Anger up. With 3+: the fire burns and the wood drops by 3.
11. Try the lagoon without the fishing line: no gather prompt. With it and one NPC: food comes in.
12. Search Alex's stash: C3 and the radio battery. Put the battery in the radio at camp: F1 shows Respect up for everyone and Fear up for Alex.
13. All EditMode tests pass (126 at time of writing, including `SurvivalTests`, `OverheardTests` and `PrivateTalkTests`). Zero Console errors.

## PR checklist

- [ ] Description per `AGENTS.md` (Summary, How to test, Acceptance checklist, Spec questions, GIF)
- [ ] GIF 1: sneaking up on an NPC talk, then being noticed and hearing a cover line
- [ ] GIF 2: a pull-aside, then the leak at the campfire
- [ ] Top-down screenshot of forage spots and talk spots, with sightlines
- [ ] No ids, thresholds or authored text in MonoBehaviours
- [ ] Input System only; G added to the existing action map
