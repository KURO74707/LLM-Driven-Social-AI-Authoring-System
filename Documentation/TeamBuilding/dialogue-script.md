# Team Building: NPC dialogue script (Days 1-3)

Readable copy of `Assets/TeamBuilding/Scripts/Core/IslandTalkContent.cs` and `DayThreeContent.cs`. The code is the source; edit there (or in the generated assets) and regenerate this file.

- **NPC talks** play at a spot whether or not the player is there. *Cover* is what the speaker says instead if they notice a player they don't trust (no cover = they go quiet). **Fact** = hearing it clearly counts as that NPC revealing the fact.
- **Phone** = DMs to the player, group chat and app notifications, on the same timer as the story beats.
- **Reactions** fire when something happens to an NPC, once per NPC per trigger per day.

## Day 1: NPC talks

### Priya and Morgan arguing at the spring
`t1_priya_morgan_spring` · at `spring` · 45 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Priya | We agreed this morning. It was an accident. | The water's safe. I checked. |  |
| Morgan | You pulled me aside, Priya. That's why I was late. | Fine. Whatever. | m2_priya_pulled_aside |
| Priya | Keep your voice down. That conversation didn't happen. | (goes quiet) |  |
| Morgan | Then stop looking at me like I pushed him. | Then stop hovering. |  |

### Sam and Alex at the coconut grove
`t1_sam_alex_grove` · at `coconut_grove` · 90 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Sam | I keep seeing it. Morgan's hand, right before he fell. | These coconuts are impossible. |  |
| Alex | Yeah. Morgan. Makes sense. Totally. | Hit it on a rock. |  |
| Sam | You didn't even look up. Where were you this morning? | (goes quiet) |  |
| Alex | Tent. Napping. Ask anyone. | Around. |  |
| Sam | Nobody was at the tents, Alex. I checked. | (goes quiet) |  |

### Morgan and Alex at the wreck
`t1_morgan_alex_wreck` · at `wreck_debris` · 30 s after job started

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Morgan | You were up early. I heard your tent zip. | Grab that end. |  |
| Alex | Bladder of a man my age. Want details? | Grab it yourself. |  |
| Morgan | Greg kept saying he needed a word with you. | (goes quiet) |  |
| Alex | Greg needed a word with everyone. He loved a word. | Greg loved meetings. |  |

### Priya taking Sam's statement at camp
`t1_priya_sam_camp` · at `camp` · 20 s after rope found

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Priya | Sam, I need a short statement for HR. Just what you saw. | Sam, have you hydrated? |  |
| Sam | Morgan's hand. And I was holding my phone, I took— | I'm fine. Totally fine. |  |
| Priya | Took what? | (goes quiet) |  |
| Sam | Nothing. A breath. I took a breath. | Nothing! |  |

## Day 1: phone and story beats

| When | From | Where | Message |
| --- | --- | --- | --- |
| 5 s after start | App | Notification | We're saddened to hear of an incident at Team Offsite 2026. Your wellbeing matters! 💙 |
| 15 s after start | Priya | Group chat | Team, let's keep details off the channel until we've all spoken. 🙏 |
| 22 s after start | Morgan | Group chat | Translation: don't say anything HR can't edit. |
| 30 s after start | App | Notification | Today's KPIs: 🥥 food 4 · 💧 water 4 · 🔥 firewood 3 · 🪢 rope 1 |
| 75 s after start | Alex | DM | Heads up. Sam's telling everyone it was Morgan. Might want to listen to Sam. |
| 140 s after start | Morgan | DM | Enjoy the title while it lasts. |
| 6 s after rope found | Sam | DM | did u find something up there? u were gone a while |
| 3 s after job done | Priya | DM | Thank you for holding everyone together today. Could we talk privately tonight? |
| 8 s after job done | Sam | Group chat | does anyone else think we should not be sleeping alone tonight |
| 12 s after job done | Alex | Group chat | I'll take first watch. Of the snacks. |

## Day 2: NPC talks

### Alex asking Priya about the report by the log pile
`t2_alex_priya_stash` · at `log_pile` · 10 s after first log delivered

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Priya | I'm writing up the incident. Routine. I'll need everyone's statements. | Lift with your legs, Alex. |  |
| Alex | Does the report cover expenses? Receipts? Anything like that? | Sure. |  |
| Priya | Why would it? There was a restructuring announcement planned, that's all. | It's a safety report, Alex. | p2_layoffs_planned |
| Alex | Restructuring. Great. Love that for us. | (goes quiet) |  |

### Morgan cornering Sam on the beach
`t2_morgan_sam_beach` · at `beach` · 60 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Morgan | Delete the post, Sam. | Two to a log. Move. |  |
| Sam | I can't, HR already saw it. | I'm moving! |  |
| Morgan | What were you even doing up there with your phone out? | (goes quiet) |  |
| Sam | A photo for the culture feed. Greg told me to! | Nothing! Breathing! | s2_took_photo |
| Morgan | A photo. Of course. Did you look at it? | (goes quiet) |  |

### Sam asking Priya about the layoffs
`t2_sam_priya_grove` · at `coconut_grove` · 150 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Sam | Alex said restructuring. Am I getting fired on an island? | Coconut count is up! |  |
| Priya | Nobody is getting fired on an island, Sam. | Hydrate, Sam. |  |
| Sam | That's not a no. | (goes quiet) |  |
| Priya | It's not a conversation for today. | Later, Sam. |  |

### Morgan and Priya behind the tents
`t2_morgan_priya_tents` · at `tents` · 60 s after player sits at the fire

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Morgan | If they find out you told me early, you're done too. | Nice night. |  |
| Priya | I told you about the layoffs because you deserved to know. | Goodnight, Morgan. | p3_spoke_to_morgan |
| Morgan | And it made me late. And Greg's dead. | (goes quiet) |  |
| Priya | The rope killed Greg. Write that down. | (goes quiet) |  |

### Alex sounding out Morgan about the boat
`t2_night_whisper` · at `tents` · 120 s after player sits at the fire

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Alex | Boat fits four. Thought about who stays? | Cold one tonight. |  |
| Morgan | The kid. Sam's been lying since day one. | (goes quiet) |  |
| Alex | Yeah. Sam. I'd back that. | Yeah. |  |
| Morgan | You'd back anything that isn't you, Alex. | (goes quiet) |  |

## Day 2: phone and story beats

| When | From | Where | Message |
| --- | --- | --- | --- |
| 30 s after start | App | Notification | Today's KPIs: 🥥 food 5 · 💧 water 5 · 🔥 firewood 3 · 🪵 logs 3 |
| 45 s after start | Sam | DM | morgan won't stop staring at me. can i carry with you? |
| 110 s after start | Morgan | DM | Ask Sam to show you the photo. Then tell me I pushed him. |
| 15 s after first log delivered | Alex | DM | Logs are heavy. You don't need to come back to the pile. I've got it. |
| 220 s after start | App | Notification | 📊 Quick poll: how would you rate today's teamwork? 1-5 ⭐ |
| 10 s after job done | Priya | DM | Could you send me a short statement for the report? Facts only. 🙏 |
| 15 s after job done | Sam | Group chat | whoever took the last granola bar i know it was u alex |
| 19 s after job done | Alex | Group chat | Allegations. |

## Day 3: NPC talks

### Alex telling Sam to delete the photo
`t3_alex_sam_dock` · at `dock` · 40 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Alex | Hey, kid. That photo. Delete it, for your own good. | Nice morning for it. |  |
| Sam | Why? It shows Morgan. | Morning. |  |
| Alex | It shows a lot of things. HR loves context. | (goes quiet) |  |
| Sam | ...you're in the background, aren't you. | (goes quiet) |  |

### Priya confronting Alex about the audit
`t3_priya_alex_camp` · at `camp` · 100 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Priya | Greg's laptop had your expense file open, Alex. | Packing up, Alex? |  |
| Alex | Fine. Greg wanted to see me about expenses. So what? | Almost. | a2_audit |
| Priya | So he's dead, and your audit is cancelled. | (goes quiet) |  |
| Alex | Careful, Priya. You told Morgan things you shouldn't have. | Careful on the rocks. |  |

### Morgan and Sam on the beach before the ship
`t3_morgan_sam_beach` · at `beach` · 160 s after start of day

| Who | Line | Cover (if they notice you) | Fact |
| --- | --- | --- | --- |
| Morgan | Sam. If you saw my hand, you saw I was too late. | Sam. Boat. Now. |  |
| Sam | ...you were reaching for him. not pushing. | ok ok. |  |
| Morgan | Yeah. I was. | (goes quiet) |  |

## Day 3: phone and story beats

| When | From | Where | Message |
| --- | --- | --- | --- |
| 1 s after start | App | Notification | Final day of Team Offsite 2026! Checkout is at noon. 🧳 |
| 8 s after start | Priya | Group chat | Let's agree on one statement before pickup. I'll draft it. 🙏 |
| 13 s after start | Morgan | Group chat | Priya's drafting our memories now. |
| 0 s after ship sighted | — | Stage | A ship on the horizon. The wrecked boat at the dock fits four. There are five of you. |
| 4 s after ship sighted | App | Notification | 📣 Reminder: leave no colleague behind! (Capacity limits may apply.) |
| 2 s after ship stops | Morgan | Out loud | Boat's in the water first. Then we decide who waits. |
| 3 s after boat launched | — | Stage | Four seats. Everyone looks at you. You're the lead. |
| 25 s after start | Sam | DM | if i show u the photo, do u promise i'm on the boat? |
| 60 s after start | Alex | DM | Whatever happens today, I'm a team player. You know that. |
| 90 s after start | Morgan | DM | Boat fits four. Make sure it's the right four. |
| 6 s after ship sighted | Priya | DM | Whatever you decide at the boat, I'll need it documented. 🙏 |
| 9 s after ship sighted | Sam | Group chat | SHIP SHIP SHIP |
| 13 s after ship sighted | Alex | Group chat | Great. Love that. Very excited. |

## Day 3: the accusation and the vote

| | Morgan | Sam | Alex | Priya |
| --- | --- | --- | --- | --- |
| When accused | Of course. Blame the guy who tried to catch him. | please. i have a reference letter pending. | Me? I can't even open a coconut. | I'll need that accusation in writing. |
| Votes with you (respect) | I hate this. But you're right. | ok. i trust you. | ...Fine. Boss's call. | I'll support the team lead's decision. |
| Votes with you (fear) | Fine. Your way. For now. | whatever you say. please don't look at me like that. | Sure, sure. Whatever you want. | Noted. Under protest. |
| Votes their own suspect | [Target]. Obviously. | it's [Target]. i know what i saw. | [Target]. We all saw the hand. | [Target], if I must. |
| Abstains | I'm not naming anyone. | I'm not naming anyone. | I'm not naming anyone. | It was an accident. I'm not naming anyone. |

[Target] is who they vote for.

## Endings

| Ending | Card text |
| --- | --- |
| Promoted | Alex stays behind. On the boat they make room for you, and back at the office they vouch for you. The app pings: "Congrats on your new role! 🎉" |
| Right call, wrong way | Alex stays behind. On the boat nobody speaks to you. Priya logs a concern about your leadership style. |
| Wrong person | [Stays] stays behind. Alex sits next to you on the way home and offers you a snack. |
| Voted off the island | The vote is clear, and it's you. Four seats, four coworkers. The app pings: "Your access has been updated." |
| Mutiny | Nobody waits for a vote. They push off without you. The app pings: "Team Offsite 2026: complete ✅" |
| Hostile takeover | Morgan steps up. "I'll decide." The group agrees, and Morgan decides it's you. |

**What really happened** (top of the receipt): Alex cut the safety rope halfway the night before, with his multitool. He wanted Greg in hospital, not dead: Greg had booked a private audit of Alex's expenses. Priya pulled Morgan aside five minutes before the fall to warn him about the layoffs, so Morgan was late to catch. Sam's photo caught Morgan reaching, too late, with Alex by the anchor tree. Alex hid the radio battery so nobody could call for help before he'd dumped the evidence.

## Reactions (any day)

| Trigger | Morgan | Sam | Alex | Priya |
| --- | --- | --- | --- | --- |
| Saw you alone with the same person twice (DM) | Cozy chats with [Partner]. Planning my retirement party? | are u and [Partner] talking about me | You and [Partner]. Cute. Careful. | I've noticed a lot of one-on-ones with [Partner]. Just flagging. |
| You left them out of dinner on purpose (DM) | Noted. | sorry, did i do something wrong? | Good thing I brought my own. | I'll be documenting tonight's meal distribution. |
| Someone passed on what you said (DM) | [Partner] told me what you said. Say it to my face. | [Partner] told me what u said. was it true | Word travels fast on a small island, boss. | [Partner] shared something concerning. We should discuss. |
| Refuses to be pulled aside (out loud) | Anything you say to me, you say to everyone. | um. can we just talk here | I'm good right here, boss. | I'd prefer a witness present. |
| Caught you listening in (DM) | Enjoying the view? | were u listening to us?? | Hiding behind a rock. Very leadership. | If you have questions, my door is open. There is no door. |
| Posts your DM to the group chat (caption) | 📸 Our fearless leader, everyone. | 📸 sorry but people should see this | 📸 lol | 📸 Sharing for transparency. |

[Player] and [Partner] are filled in with the player's name and the other person's name.
