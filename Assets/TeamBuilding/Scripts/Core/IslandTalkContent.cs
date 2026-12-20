using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>Something that just happened to an NPC that makes them text the player (or speak up).</summary>
    public enum ReactionTrigger
    {
        /// <summary>They've now seen the player alone with the same person too often (PrivateTalkLog.RecordSeen).</summary>
        SuspicionRaised,
        /// <summary>The player left them out of dinner on purpose (RationResult.OnPurpose).</summary>
        StarvedOnPurpose,
        /// <summary>Someone passed on what the player said in private; this NPC was the listener (LeakReport).</summary>
        LeakHeard,
        /// <summary>They refused to be pulled aside. Said out loud, not texted.</summary>
        PullAsideRefused,
        /// <summary>They noticed the player listening in and switched to a cover line (OverheardOutcome.Covered).</summary>
        NoticedEavesdropping,
        /// <summary>The caption they post with a DM screenshot in the group chat (PrivateTalkLog.Screenshot).</summary>
        Screenshot
    }

    /// <summary>An authored reaction line. [Player] and [Partner] are filled in by <see cref="ReactiveMessages.Fill"/>.</summary>
    public sealed class ReactiveMessage
    {
        public ReactionTrigger Trigger { get; }
        public string NpcId { get; }
        public BeatChannel Channel { get; }
        public string Text { get; }

        public ReactiveMessage(ReactionTrigger trigger, string npcId, BeatChannel channel, string text)
        {
            Trigger = trigger;
            NpcId = npcId;
            Channel = channel;
            Text = text ?? string.Empty;
        }
    }

    /// <summary>
    /// Picks the authored reaction for a trigger and NPC, at most once per trigger, NPC and day, so the phone feels
    /// alive without spamming. Runtime posts it to the channel given (DM, group chat, or Say for refusals).
    /// </summary>
    public sealed class ReactiveMessages
    {
        private readonly List<ReactiveMessage> messages;
        private readonly HashSet<(ReactionTrigger, string, int)> fired = new HashSet<(ReactionTrigger, string, int)>();

        public ReactiveMessages(IEnumerable<ReactiveMessage> messages)
        {
            this.messages = (messages ?? Enumerable.Empty<ReactiveMessage>()).ToList();
        }

        public IReadOnlyList<ReactiveMessage> All => messages;

        public bool TryFire(ReactionTrigger trigger, string npcId, int day, out ReactiveMessage message)
        {
            message = messages.FirstOrDefault(m => m.Trigger == trigger && m.NpcId == npcId);
            if (message == null || !fired.Add((trigger, npcId, day))) { message = null; return false; }
            return true;
        }

        public static string Fill(string text, string playerName, string partnerName = null) =>
            (text ?? string.Empty)
                .Replace("[Player]", string.IsNullOrWhiteSpace(playerName) ? "you" : playerName)
                .Replace("[Partner]", string.IsNullOrWhiteSpace(partnerName) ? "them" : partnerName);
    }

    /// <summary>
    /// Authored NPC-to-NPC talks, phone moments (DMs to the player, group chat) and reactions for Days 1-3. In code
    /// for tests and the asset generator; designers tune the generated assets. Every line is 15 words or fewer.
    /// Every line that reveals a fact has a cover line, so the truth is only heard by a player who sneaks close.
    /// </summary>
    public static class IslandTalkContent
    {
        /// <summary>Day 1 milestone: the player picked up the cut rope (C1).</summary>
        public const string RopeFound = "rope_found";

        private static ConversationLine L(string speaker, string text, string cover = null, string fact = null) =>
            new ConversationLine(speaker, text, cover, fact);

        public static IReadOnlyList<NpcConversation> Conversations(int day) => All().Where(c => c.Day == day).ToList();

        public static IReadOnlyList<NpcConversation> All() => new[]
        {
            // ---------- Day 1 (morning after Greg's death) ----------
            new NpcConversation("t1_priya_morgan_spring", 1, new[] { "priya", "morgan" }, "spring", null, 45, new[]
            {
                L("priya", "We agreed this morning. It was an accident.", "The water's safe. I checked."),
                L("morgan", "You pulled me aside, Priya. That's why I was late.", "Fine. Whatever.", "m2_priya_pulled_aside"),
                L("priya", "Keep your voice down. That conversation didn't happen."),
                L("morgan", "Then stop looking at me like I pushed him.", "Then stop hovering.")
            }, "Priya and Morgan arguing at the spring"),

            new NpcConversation("t1_sam_alex_grove", 1, new[] { "sam", "alex" }, "coconut_grove", null, 90, new[]
            {
                L("sam", "I keep seeing it. Morgan's hand, right before he fell.", "These coconuts are impossible."),
                L("alex", "Yeah. Morgan. Makes sense. Totally.", "Hit it on a rock."),
                L("sam", "You didn't even look up. Where were you this morning?"),
                L("alex", "Tent. Napping. Ask anyone.", "Around."),
                L("sam", "Nobody was at the tents, Alex. I checked.")
            }, "Sam and Alex at the coconut grove"),

            new NpcConversation("t1_morgan_alex_wreck", 1, new[] { "morgan", "alex" }, "wreck_debris", "job_started", 30, new[]
            {
                L("morgan", "You were up early. I heard your tent zip.", "Grab that end."),
                L("alex", "Bladder of a man my age. Want details?", "Grab it yourself."),
                L("morgan", "Greg kept saying he needed a word with you."),
                L("alex", "Greg needed a word with everyone. He loved a word.", "Greg loved meetings.")
            }, "Morgan and Alex at the wreck"),

            new NpcConversation("t1_priya_sam_camp", 1, new[] { "priya", "sam" }, "camp", RopeFound, 20, new[]
            {
                L("priya", "Sam, I need a short statement for HR. Just what you saw.", "Sam, have you hydrated?"),
                L("sam", "Morgan's hand. And I was holding my phone, I took—", "I'm fine. Totally fine."),
                L("priya", "Took what?"),
                L("sam", "Nothing. A breath. I took a breath.", "Nothing!")
            }, "Priya taking Sam's statement at camp"),

            // ---------- Day 2 (forage, SOS sign, evening) ----------
            new NpcConversation("t2_alex_priya_stash", 2, new[] { "alex", "priya" }, "log_pile", DayTwoContent.Milestones.FirstTrip, 10, new[]
            {
                L("priya", "I'm writing up the incident. Routine. I'll need everyone's statements.", "Lift with your legs, Alex."),
                L("alex", "Does the report cover expenses? Receipts? Anything like that?", "Sure."),
                L("priya", "Why would it? There was a restructuring announcement planned, that's all.", "It's a safety report, Alex.", "p2_layoffs_planned"),
                L("alex", "Restructuring. Great. Love that for us.")
            }, "Alex asking Priya about the report by the log pile"),

            new NpcConversation("t2_morgan_sam_beach", 2, new[] { "morgan", "sam" }, "beach", null, 60, new[]
            {
                L("morgan", "Delete the post, Sam.", "Two to a log. Move."),
                L("sam", "I can't, HR already saw it.", "I'm moving!"),
                L("morgan", "What were you even doing up there with your phone out?"),
                L("sam", "A photo for the culture feed. Greg told me to!", "Nothing! Breathing!", "s2_took_photo"),
                L("morgan", "A photo. Of course. Did you look at it?")
            }, "Morgan cornering Sam on the beach"),

            new NpcConversation("t2_sam_priya_grove", 2, new[] { "sam", "priya" }, "coconut_grove", null, 150, new[]
            {
                L("sam", "Alex said restructuring. Am I getting fired on an island?", "Coconut count is up!"),
                L("priya", "Nobody is getting fired on an island, Sam.", "Hydrate, Sam."),
                L("sam", "That's not a no."),
                L("priya", "It's not a conversation for today.", "Later, Sam.")
            }, "Sam asking Priya about the layoffs"),

            new NpcConversation("t2_morgan_priya_tents", 2, new[] { "morgan", "priya" }, "tents", DayTwoContent.Milestones.SatAtFire, 60, new[]
            {
                L("morgan", "If they find out you told me early, you're done too.", "Nice night."),
                L("priya", "I told you about the layoffs because you deserved to know.", "Goodnight, Morgan.", "p3_spoke_to_morgan"),
                L("morgan", "And it made me late. And Greg's dead."),
                L("priya", "The rope killed Greg. Write that down.")
            }, "Morgan and Priya behind the tents"),

            new NpcConversation("t2_night_whisper", 2, new[] { "alex", "morgan" }, "tents", DayTwoContent.Milestones.SatAtFire, 120, new[]
            {
                L("alex", "Boat fits four. Thought about who stays?", "Cold one tonight."),
                L("morgan", "The kid. Sam's been lying since day one."),
                L("alex", "Yeah. Sam. I'd back that.", "Yeah."),
                L("morgan", "You'd back anything that isn't you, Alex.")
            }, "Alex sounding out Morgan about the boat"),

            // ---------- Day 3 (the ship, the boat) ----------
            new NpcConversation("t3_alex_sam_dock", 3, new[] { "alex", "sam" }, "dock", null, 40, new[]
            {
                L("alex", "Hey, kid. That photo. Delete it, for your own good.", "Nice morning for it."),
                L("sam", "Why? It shows Morgan.", "Morning."),
                L("alex", "It shows a lot of things. HR loves context."),
                L("sam", "...you're in the background, aren't you.")
            }, "Alex telling Sam to delete the photo"),

            new NpcConversation("t3_priya_alex_camp", 3, new[] { "priya", "alex" }, "camp", null, 100, new[]
            {
                L("priya", "Greg's laptop had your expense file open, Alex.", "Packing up, Alex?"),
                L("alex", "Fine. Greg wanted to see me about expenses. So what?", "Almost.", "a2_audit"),
                L("priya", "So he's dead, and your audit is cancelled."),
                L("alex", "Careful, Priya. You told Morgan things you shouldn't have.", "Careful on the rocks.")
            }, "Priya confronting Alex about the audit"),

            new NpcConversation("t3_morgan_sam_beach", 3, new[] { "morgan", "sam" }, "beach", null, 160, new[]
            {
                L("morgan", "Sam. If you saw my hand, you saw I was too late.", "Sam. Boat. Now."),
                L("sam", "...you were reaching for him. not pushing.", "ok ok."),
                L("morgan", "Yeah. I was.")
            }, "Morgan and Sam on the beach before the ship")
        };

        /// <summary>
        /// DMs to the player and group chat moments, per day. Same scheduler as the Day 0 and Day 2 beats. Day 2's
        /// list adds to <see cref="DayTwoContent.MorningBeats"/>; run both through one BeatScheduler.
        /// </summary>
        public static IReadOnlyList<StoryBeat> PhoneBeats(int day) => day == 1 ? DayOnePhone() : day == 2 ? DayTwoPhone() : day == 3 ? DayThreePhone() : new StoryBeat[0];

        private static StoryBeat[] DayOnePhone() => new[]
        {
            new StoryBeat("d1_app_condolence", null, 5, null, BeatChannel.Notification, "We're saddened to hear of an incident at Team Offsite 2026. Your wellbeing matters! 💙"),
            new StoryBeat("d1_priya_group", null, 15, "priya", BeatChannel.GroupChat, "Team, let's keep details off the channel until we've all spoken. 🙏"),
            new StoryBeat("d1_morgan_group", null, 22, "morgan", BeatChannel.GroupChat, "Translation: don't say anything HR can't edit."),
            new StoryBeat("d1_quota", null, 30, null, BeatChannel.Notification, "Today's KPIs: 🥥 food 4 · 💧 water 4 · 🔥 firewood 3 · 🪢 rope 1"),
            new StoryBeat("d1_alex_dm", null, 75, "alex", BeatChannel.DirectMessage, "Heads up. Sam's telling everyone it was Morgan. Might want to listen to Sam."),
            new StoryBeat("d1_morgan_dm", null, 140, "morgan", BeatChannel.DirectMessage, "Enjoy the title while it lasts."),
            new StoryBeat("d1_sam_dm", RopeFound, 6, "sam", BeatChannel.DirectMessage, "did u find something up there? u were gone a while"),
            new StoryBeat("d1_priya_dm", "job_done", 3, "priya", BeatChannel.DirectMessage, "Thank you for holding everyone together today. Could we talk privately tonight?"),
            new StoryBeat("d1_sam_group", "job_done", 8, "sam", BeatChannel.GroupChat, "does anyone else think we should not be sleeping alone tonight"),
            new StoryBeat("d1_alex_group", "job_done", 12, "alex", BeatChannel.GroupChat, "I'll take first watch. Of the snacks.")
        };

        private static StoryBeat[] DayTwoPhone() => new[]
        {
            new StoryBeat("d2_quota", null, 30, null, BeatChannel.Notification, "Today's KPIs: 🥥 food 5 · 💧 water 5 · 🔥 firewood 3 · 🪵 logs 3"),
            new StoryBeat("d2_sam_dm", null, 45, "sam", BeatChannel.DirectMessage, "morgan won't stop staring at me. can i carry with you?"),
            new StoryBeat("d2_morgan_dm", null, 110, "morgan", BeatChannel.DirectMessage, "Ask Sam to show you the photo. Then tell me I pushed him."),
            new StoryBeat("d2_alex_dm", DayTwoContent.Milestones.FirstTrip, 15, "alex", BeatChannel.DirectMessage, "Logs are heavy. You don't need to come back to the pile. I've got it."),
            new StoryBeat("d2_poll", null, 220, null, BeatChannel.Notification, "📊 Quick poll: how would you rate today's teamwork? 1-5 ⭐"),
            new StoryBeat("d2_priya_dm", DayTwoContent.Milestones.JobDone, 10, "priya", BeatChannel.DirectMessage, "Could you send me a short statement for the report? Facts only. 🙏"),
            new StoryBeat("d2_sam_group", DayTwoContent.Milestones.JobDone, 15, "sam", BeatChannel.GroupChat, "whoever took the last granola bar i know it was u alex"),
            new StoryBeat("d2_alex_group", DayTwoContent.Milestones.JobDone, 19, "alex", BeatChannel.GroupChat, "Allegations.")
        };

        private static StoryBeat[] DayThreePhone() => new[]
        {
            new StoryBeat("d3_sam_dm", null, 25, "sam", BeatChannel.DirectMessage, "if i show u the photo, do u promise i'm on the boat?"),
            new StoryBeat("d3_alex_dm", null, 60, "alex", BeatChannel.DirectMessage, "Whatever happens today, I'm a team player. You know that."),
            new StoryBeat("d3_morgan_dm", null, 90, "morgan", BeatChannel.DirectMessage, "Boat fits four. Make sure it's the right four."),
            new StoryBeat("d3_priya_dm", DayThreeContent.Milestones.ShipSighted, 6, "priya", BeatChannel.DirectMessage, "Whatever you decide at the boat, I'll need it documented. 🙏"),
            new StoryBeat("d3_sam_group", DayThreeContent.Milestones.ShipSighted, 9, "sam", BeatChannel.GroupChat, "SHIP SHIP SHIP"),
            new StoryBeat("d3_alex_group", DayThreeContent.Milestones.ShipSighted, 13, "alex", BeatChannel.GroupChat, "Great. Love that. Very excited.")
        };

        /// <summary>One reaction per NPC per trigger. Refusals are said out loud; screenshots are group-chat captions; the rest are DMs.</summary>
        public static ReactiveMessages Reactions() => new ReactiveMessages(new[]
        {
            R(ReactionTrigger.SuspicionRaised, "morgan", "Cozy chats with [Partner]. Planning my retirement party?"),
            R(ReactionTrigger.SuspicionRaised, "sam", "are u and [Partner] talking about me"),
            R(ReactionTrigger.SuspicionRaised, "alex", "You and [Partner]. Cute. Careful."),
            R(ReactionTrigger.SuspicionRaised, "priya", "I've noticed a lot of one-on-ones with [Partner]. Just flagging."),

            R(ReactionTrigger.StarvedOnPurpose, "morgan", "Noted."),
            R(ReactionTrigger.StarvedOnPurpose, "sam", "sorry, did i do something wrong?"),
            R(ReactionTrigger.StarvedOnPurpose, "alex", "Good thing I brought my own."),
            R(ReactionTrigger.StarvedOnPurpose, "priya", "I'll be documenting tonight's meal distribution."),

            R(ReactionTrigger.LeakHeard, "morgan", "[Partner] told me what you said. Say it to my face."),
            R(ReactionTrigger.LeakHeard, "sam", "[Partner] told me what u said. was it true"),
            R(ReactionTrigger.LeakHeard, "alex", "Word travels fast on a small island, boss."),
            R(ReactionTrigger.LeakHeard, "priya", "[Partner] shared something concerning. We should discuss."),

            R(ReactionTrigger.PullAsideRefused, "morgan", "Anything you say to me, you say to everyone.", BeatChannel.Say),
            R(ReactionTrigger.PullAsideRefused, "sam", "um. can we just talk here", BeatChannel.Say),
            R(ReactionTrigger.PullAsideRefused, "alex", "I'm good right here, boss.", BeatChannel.Say),
            R(ReactionTrigger.PullAsideRefused, "priya", "I'd prefer a witness present.", BeatChannel.Say),

            R(ReactionTrigger.NoticedEavesdropping, "morgan", "Enjoying the view?"),
            R(ReactionTrigger.NoticedEavesdropping, "sam", "were u listening to us??"),
            R(ReactionTrigger.NoticedEavesdropping, "alex", "Hiding behind a rock. Very leadership."),
            R(ReactionTrigger.NoticedEavesdropping, "priya", "If you have questions, my door is open. There is no door."),

            R(ReactionTrigger.Screenshot, "morgan", "📸 Our fearless leader, everyone.", BeatChannel.GroupChat),
            R(ReactionTrigger.Screenshot, "sam", "📸 sorry but people should see this", BeatChannel.GroupChat),
            R(ReactionTrigger.Screenshot, "alex", "📸 lol", BeatChannel.GroupChat),
            R(ReactionTrigger.Screenshot, "priya", "📸 Sharing for transparency.", BeatChannel.GroupChat)
        });

        private static ReactiveMessage R(ReactionTrigger trigger, string npc, string text, BeatChannel channel = BeatChannel.DirectMessage) =>
            new ReactiveMessage(trigger, npc, channel, text);
    }
}
