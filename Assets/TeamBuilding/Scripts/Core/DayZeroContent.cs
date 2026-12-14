using System.Collections.Generic;

namespace TeamBuilding.Social
{
    /// <summary>
    /// Day 0 (arrival, Greg alive) content from the design doc, in code for tests and the asset generator.
    /// Designers tune the generated assets, not this file.
    /// </summary>
    public static class DayZeroContent
    {
        public const string Greg = "greg";
        public const string Sam = "sam";
        public const string Arrival = "Day 0, dusk. Just off the boat. Carry the supply crate to camp together.";
        public const string Dinner = "Day 0, dinner around the fire. Playing two truths and a lie.";
        public const string JoinFire = "Join everyone at the fire.";
        public const string LookAway = "Check both sides of the crate. Turn away, then look back.";
        public const string Unwind = "Dinner starts soon. Catch up with your team or head to the fire.";
        public const string WaitForGroup = "Check the team chat for Morgan's next post.";
        public const string Evening = "Stay near the fire. Listen to the conversations around you.";
        public const string NoNotes = "Nobody's made up their mind about you yet.";
        public const string Deflection = "Tomorrow, champ! No shop talk on the island.";
        public const string AppIntro = "Talk out loud to people nearby. Choose a name below, then type a line.";
        public const string AskAnother = "Choose a different coworker for your second request.";
        public const string RightGuess = "Right! You caught the lie.";
        public const string WrongGuess = "Wrong. That one was true.";
        public const string SleepPrompt = "E   /   Sleep";
        public const string EndTitle = "Day 0 complete";

        // The teller can react to being called out without rewriting an authored truth.
        public static IReadOnlyList<string> GuessReactions(SocialEvent e, string responder)
        {
            if (!e.GuessCorrect.HasValue || e.TargetId != responder) return null;
            return e.GuessCorrect.Value
                ? new[] { "You got me.", "Fine, that was the lie.", "I was hoping you'd fall for that one.", "Guilty. Can we leave this out of my review?" }
                : new[] { "That one's true, actually.", "You think I'd make that up?", "Believe it or not, that really is true.", "Ouch. That's one of my truths." };
        }

        // Even if the model echoes a leading question, Greg cannot confirm tomorrow's news.
        public static string GuardReply(string id, string question, string reply)
        {
            if (id != Greg) return reply;
            string topic = (question + " " + reply).ToLowerInvariant();
            if (System.Text.RegularExpressions.Regex.IsMatch(topic, @"\bwork\b")) return Deflection;
            foreach (string word in new[] { "audit", "layoff", "lay off", "laid off", "downsizing", "restructur", "expense", "fired", "budget", "job cut" })
                if (topic.Contains(word)) return Deflection;
            return reply;
        }

        /// <summary>
        /// Greg on rails: cheesy, upbeat, and he knows nothing the LLM could leak. Layoffs, the audit and the
        /// details of tomorrow's announcement are not in his prompt at all; scripted beats deliver the hints.
        /// </summary>
        public static NpcDefinition GregDefinition() => new NpcDefinition(Greg, "Greg", "the regional manager who organized the retreat",
            "Relentlessly upbeat, loves team-building clichés, calls everyone 'champ', laughs at his own jokes. Avoids any talk of work.",
            "Keep everyone excited about the retreat. Keep work talk off the island tonight.",
            new PersonalityTraits(pride: 3, courage: 3, agreeableness: 5, ambition: 3), status: 5,
            new[] { new HotButton("work_talk", "anyone pushing him about work news, budgets or the company's plans") },
            new[]
            {
                Fact.Always("g1_trust_fall", "Tomorrow, nine sharp: trust fall at the cliff lookout! Ropes, harness, the works."),
                Fact.Always("g2_tonight", "Tonight is about bonding: dinner by the fire and two truths and a lie."),
                Fact.Always("g3_no_shop_talk", "Whenever anyone asks about work news: '" + Deflection + "'"),
                Fact.Always("g4_team_lead", "He picked the player as team lead for the weekend because 'fresh eyes, fresh energy'.")
            },
            fearLie: "", fearMakesLie: false);

        /// <summary>
        /// Day 0 fact sheets: nothing has happened yet, so the death facts don't apply. Small gated facts teach
        /// that trust and respect open people up, and quietly hint at tomorrow.
        /// </summary>
        public static IReadOnlyList<Fact> FactsFor(string npcId)
        {
            switch (npcId)
            {
                case "morgan": return new[]
                {
                    Fact.Always("m0_veteran", "Six years here. I know exactly how these retreats go."),
                    new Fact("m0_wanted_lead", "Between us, I assumed Greg would pick me as lead.", new FactRoute(minRespect: 60), new FactRoute(minAnger: 75, requiresHotButton: true))
                };
                case "sam": return new[]
                {
                    Fact.Always("s0_first_retreat", "It's my first retreat. I really want to make a good impression."),
                    new Fact("s0_restructuring", "I overheard someone say 'restructuring'. Is that bad? That sounds bad.", new FactRoute(minTrust: 55))
                };
                case "alex": return new[]
                {
                    Fact.Always("a0_meetings_with_sand", "Retreats are just meetings with sand."),
                    new Fact("a0_greg_weird", "Greg's been weird with me all week. Don't ask.", new FactRoute(minTrust: 60), new FactRoute(minAnger: 75, requiresHotButton: true))
                };
                case "priya": return new[]
                {
                    Fact.Always("p0_compliant", "I'm here to make sure everyone has a safe, compliant weekend."),
                    new Fact("p0_paperwork", "Greg asked me to bring some paperwork for tomorrow. Nothing to worry about.", new FactRoute(minTrust: 60))
                };
                default: return new Fact[0];
            }
        }

        /// <summary>The Day 0 cast: Greg plus the core four with their Day 0 fact sheets (fear lies off: nothing to hide yet).</summary>
        public static IReadOnlyList<NpcDefinition> Cast()
        {
            var cast = new List<NpcDefinition> { GregDefinition() };
            foreach (var npc in TeamBuildingCast.CoreCast()) cast.Add(npc.WithFacts(FactsFor(npc.Id), fearLie: ""));
            return cast;
        }

        public static IReadOnlyList<TutorialStep> Steps() => new[]
        {
            new TutorialStep("walk", PlayerAction.Moved, "WASD to walk to the beach camp."),
            new TutorialStep("look", PlayerAction.LookedAround, "Move the mouse to look around."),
            new TutorialStep("open_app", PlayerAction.OpenedApp, "Your phone buzzed. Press Tab to open the company app."),
            new TutorialStep("talk", PlayerAction.Talked, "Walk up to the team. Tab / Talk  •  Pick two names in turn. Ask for help in 15 words or less.", 2),
            new TutorialStep("push", PlayerAction.Pushed, "Tab closes the app. Find the crate on the way to camp. Hold E on a yellow pad."),
            new TutorialStep("notice_slacker", PlayerAction.NoticedSlacker, "Someone stopped working while you weren't looking. Turn around."),
            new TutorialStep("read_dm", PlayerAction.ReadDm, "Tab / Chats  •  Read Sam's message when it arrives."),
            new TutorialStep("reply_dm", PlayerAction.RepliedDm, "Reply to Sam. DMs are private; nobody else sees them."),
            new TutorialStep("group", PlayerAction.PostedInGroup, "Morgan posted in the team chat. Everyone reads the group, so choose your words."),
            new TutorialStep("icebreaker", PlayerAction.GuessedIcebreaker, "Dinner: guess everyone's lie. Say what you think out loud.", 2),
            new TutorialStep("sleep", PlayerAction.Slept, "Find your tent by the fire, marked with a mint flag. Press E to sleep.")
        };

        public static IReadOnlyList<StoryBeat> Beats() => new[]
        {
            new StoryBeat("welcome", null, 2, Greg, BeatChannel.Say, "Welcome to Team Offsite 2026, champs! No laptops, no emails, just us and the ocean!"),
            new StoryBeat("app_install", null, 8, null, BeatChannel.Notification, "Company app installed. Stay connected, stay aligned! 🌴"),
            new StoryBeat("lead_pick", "open_app", 1, Greg, BeatChannel.GroupChat, "Quick one: [Player] is team lead for the weekend. Fresh eyes, fresh energy! 👍"),
            new StoryBeat("morgan_reacts", "open_app", 5, "morgan", BeatChannel.GroupChat, "Congrats, [Player]. Bold choice, Greg."),
            new StoryBeat("sam_dm", "notice_slacker", 5, "sam", BeatChannel.DirectMessage, "hey sorry to bother u, is it ok if my tent is near yours? i don't do well with the dark"),
            new StoryBeat("morgan_group", "reply_dm", 4, "morgan", BeatChannel.GroupChat, "Reminder that some of us actually carried the crate today. 🙂"),
            new StoryBeat("priya_dm", "group", 6, "priya", BeatChannel.DirectMessage, "Quick private q: has Greg said anything to you about tomorrow? Just checking."),
            new StoryBeat("dinner", "group", 20, null, BeatChannel.Stage, "Dinner by the fire.", "move_to_dinner"),
            new StoryBeat("audit_argument", "icebreaker", 3, null, BeatChannel.Stage, "Alex and Greg argue quietly at the edge of the firelight: \"...not the place for the audit, Greg.\"", "alex_greg_argue"),
            new StoryBeat("rope_gear", "icebreaker", 10, null, BeatChannel.Stage, "Someone is crouched by the trust-fall rope gear near the supply tent, then walks off into the dark.", "rope_gear_figure"),
            new StoryBeat("greg_night", "icebreaker", 25, Greg, BeatChannel.DirectMessage, "Big news tomorrow after the trust fall. Keep it under your hat, champ. 🤫")
        };

        /// <summary>Two truths and a lie. The lies quietly foreshadow the mystery.</summary>
        public static IReadOnlyList<IcebreakerTurn> Icebreaker() => new[]
        {
            new IcebreakerTurn("morgan", new[] { "I ran a marathon in under four hours.", "I've never lost an argument at work.", "I was a lifeguard for three summers." }, 1),
            new IcebreakerTurn("sam", new[] { "I've never been camping before.", "I once won a regional spelling bee.", "I'm totally fine with heights." }, 2),
            new IcebreakerTurn("alex", new[] { "I've never expensed a single snack.", "I've had this job for eleven years.", "I can tie six kinds of knots." }, 0),
            new IcebreakerTurn("priya", new[] { "I've written over two hundred incident reports.", "I speak three languages.", "I've never broken a company policy." }, 2),
            new IcebreakerTurn(Greg, new[] { "I organized this whole retreat myself.", "I hate surprises.", "I've done the trust fall eleven times." }, 1)
        };
    }
}
