using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TeamBuilding.Social.Sandbox
{
    /// <summary>Short, strict prompts and JSON schemas for the small local model.</summary>
    public static class SandboxPrompts
    {
        private static readonly string[] Targets = { "none", MotelCast.Player, MotelCast.Bram, MotelCast.Juno, MotelCast.Rook, MotelCast.Mae };

        public static JObject NpcSchema() => Schema("npc_reply", new JObject
        {
            ["reply"] = new JObject { ["type"] = "string" },
            ["trust_change"] = new JObject { ["type"] = "integer" },
            ["anger_change"] = new JObject { ["type"] = "integer" },
            ["anger_at"] = new JObject { ["type"] = "string", ["enum"] = new JArray(Targets) },
            ["help_change"] = new JObject { ["type"] = "integer" },
            ["admits_secret"] = new JObject { ["type"] = "boolean" },
            ["gives_number"] = new JObject { ["type"] = "boolean" },
        });

        public static JObject AmbientSchema() => Schema("npc_exchange", new JObject
        {
            ["line_a"] = new JObject { ["type"] = "string" },
            ["line_b"] = new JObject { ["type"] = "string" },
            ["a_anger_change"] = new JObject { ["type"] = "integer" },
            ["b_anger_change"] = new JObject { ["type"] = "integer" },
            ["whisper"] = new JObject { ["type"] = "boolean" },
        });

        private static JObject Schema(string name, JObject props) => new JObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JObject
            {
                ["name"] = name,
                ["strict"] = true,
                ["schema"] = new JObject
                {
                    ["type"] = "object",
                    ["properties"] = props,
                    ["required"] = new JArray(props.Properties().Select(p => p.Name)),
                    ["additionalProperties"] = false
                }
            }
        };

        /// <summary>System prompt for one NPC answering the player.</summary>
        public static string NpcSystem(SandboxState s, string npcId, string doingNow, string topic = null)
        {
            var c = MotelCast.Get(npcId);
            var m = s.Mind(npcId);
            var sb = new StringBuilder();
            sb.AppendLine($"You are {c.Name}, {c.Role}. {MotelCast.Setting}");
            sb.AppendLine($"Personality: {c.Personality}. Goal: {c.Goal}.");
            sb.AppendLine($"What you openly say: {c.PublicStory}");
            sb.AppendLine($"You are persuaded by: {c.Persuade}. You are angered by: {c.Buttons}.");
            sb.AppendLine($"Right now you are {doingNow}.");
            sb.AppendLine($"Trust in the traveller: {m.Trust:0}/100. Willingness to help push the crate: {m.Will:0}/100.");
            if (m.Tired) sb.AppendLine("You stopped pushing the crate because you got tired, not because you refuse. If the traveller asks you nicely to come back, grumble but agree: help_change +6 to +10. Only rudeness lowers it.");
            sb.AppendLine("Anger: " + string.Join(", ", m.AngerAt.Where(kv => kv.Value >= 10).Select(kv => $"{MotelCast.NameOf(kv.Key)} {kv.Value:0}")).DefaultIfBlank("nobody"));
            var share = SandboxRules.Shareable(npcId, s).ToList();
            var hide = SandboxRules.Hidden(npcId, s).ToList();
            if (share.Count > 0) sb.AppendLine("You may admit this if asked well: " + string.Join(" ", share.Select(x => x.Truth)));
            if (hide.Count > 0) sb.AppendLine("Hide this, deny or deflect, never invent details: " + string.Join(" ", hide.Select(x => x.Cover)) + " Deflect in fresh words each time; never reuse a sentence you already said.");
            if (s.CrateOpen) sb.AppendLine("The crate has split open: Otto's body is inside it. Everyone knows now.");
            if (!string.IsNullOrWhiteSpace(s.Situation)) sb.AppendLine(s.Situation);
            if (m.Memory.Count > 0) sb.AppendLine("You recently heard: " + string.Join(" | ", m.Memory));
            if (m.WithPlayer.Count > 0) sb.AppendLine("Your talk with the traveller so far: " + string.Join(" | ", m.WithPlayer));
            if (m.Said.Count > 0) sb.AppendLine("You already said these; do NOT repeat their words or ideas: " + string.Join(" | ", m.Said.Select(x => $"\"{x}\"")));
            if (!string.IsNullOrWhiteSpace(topic)) sb.AppendLine($"If it fits naturally, you may mention: {topic}.");
            sb.AppendLine("Answer what the traveller actually said. Vary your wording; react like a real person (a question back, a complaint, a joke, a dodge).");
            sb.AppendLine("Answer in character in at most 2 short sentences (under 30 words). Plain speech, no actions, no emojis. Never invent facts about Otto, the crate or last night.");
            sb.AppendLine("Score the traveller's line: trust_change -10..10, anger_change -10..10 and anger_at (who it is aimed at, or none), help_change -10..10 (how much more you want to help Bram push). admits_secret true only if your reply admits a secret you may admit. gives_number true if you offer your phone number.");
            return sb.ToString();
        }

        /// <summary>The player's line as the NPC experiences it.</summary>
        public static string PlayerLine(string text, Channel channel, IEnumerable<string> alsoHeardBy)
        {
            var others = (alsoHeardBy ?? Enumerable.Empty<string>()).Select(MotelCast.NameOf).ToList();
            string how = channel == Channel.Text ? "texts you"
                : channel == Channel.Whisper ? "whispers to you (nobody else hears)"
                : others.Count > 0 ? $"says out loud ({string.Join(", ", others)} can hear)" : "says to you";
            return $"The traveller {how}: \"{text}\"";
        }

        /// <summary>One call writes a two-line exchange between two NPCs.</summary>
        public static string AmbientSystem(SandboxState s, string a, string b, string topic = null)
        {
            var ca = MotelCast.Get(a);
            var cb = MotelCast.Get(b);
            var ma = s.Mind(a);
            var mb = s.Mind(b);
            var sb = new StringBuilder();
            sb.AppendLine(MotelCast.Setting);
            sb.AppendLine($"A is {ca.Name}, {ca.Role}: {ca.Personality}. Goal: {ca.Goal}. Openly says: {ca.PublicStory}");
            sb.AppendLine($"B is {cb.Name}, {cb.Role}: {cb.Personality}. Goal: {cb.Goal}. Openly says: {cb.PublicStory}");
            sb.AppendLine($"A's anger at B: {ma.Anger(b):0}/100. B's anger at A: {mb.Anger(a):0}/100.");
            sb.AppendLine("Neither reveals their secrets. " + string.Join(" ", MotelCast.SecretsOf(a).Concat(MotelCast.SecretsOf(b)).Where(x => !s.FoundSecrets.Contains(x.Id)).Select(x => $"({MotelCast.NameOf(x.Owner)} avoids: {x.Cover})")));
            if (s.CrateOpen) sb.AppendLine("The crate has split open: Otto's body is inside it.");
            var heard = ma.Memory.Concat(mb.Memory).Distinct().TakeLast(4).ToList();
            if (heard.Count > 0) sb.AppendLine("Recent gossip they might bring up: " + string.Join(" | ", heard));
            if (!string.IsNullOrWhiteSpace(s.Situation)) sb.AppendLine(s.Situation);
            if (!string.IsNullOrWhiteSpace(topic)) sb.AppendLine($"Start from this topic: {topic}.");
            var said = ma.Said.Concat(mb.Said).ToList();
            if (said.Count > 0) sb.AppendLine("Lines already used tonight; say something new: " + string.Join(" | ", said.Select(x => $"\"{x}\"")));
            sb.AppendLine("Write one short line each (under 20 words): A speaks, B answers. Plain speech, no actions, no emojis. Match their anger.");
            sb.AppendLine("a_anger_change and b_anger_change: -10..10, how much angrier each got at the other. whisper: true if they'd say this quietly.");
            return sb.ToString();
        }

        public const string AmbientUser = "Write their exchange now.";

        private static string DefaultIfBlank(this string s, string fallback) => string.IsNullOrWhiteSpace(s) ? fallback : s;
    }

    /// <summary>Lines used when LM Studio isn't running, so the sandbox still plays.</summary>
    public static class SandboxFallback
    {
        public static NpcVerdict Reply(SandboxState s, string npcId, string playerText)
        {
            var m = s.Mind(npcId);
            string text = (playerText ?? "").ToLowerInvariant();
            bool help = text.Contains("help") || text.Contains("push");
            bool rude = text.Contains("liar") || text.Contains("thief") || text.Contains("stupid") || text.Contains("idiot") || text.Contains("murder");
            string[] lines = npcId switch
            {
                MotelCast.Bram => help
                    ? new[] { "Then grab a side. This thing won't move with one man.", "Finally, someone useful. Get behind it.", "Push low, it's heavier than it looks." }
                    : new[] { "Rook says it's machine parts. Either help or step aside.", "Ice machine's broken again, if you came for ice.", "Long day. Longer if this crate doesn't move." },
                MotelCast.Juno => help
                    ? new[] { "Push it yourself if you care so much.", "Do I look like I lift crates?", "Ask Bram. That's his whole job." }
                    : new[] { "Otto went to town, if you must know.", "Keys are on Otto's ring. I'm working on it.", "Radio gets one station. Lucky me." },
                MotelCast.Rook => help
                    ? new[] { "Me? Bad back. But you look strong.", "I'm management, friend. I supervise.", "I'd love to. Doctor says no." }
                    : new[] { "Just a guest, friend. Don't worry about room 4.", "Vending machine ate my last dollar.", "Quiet night. I like quiet nights." },
                _ => help
                    ? new[] { "If it gets that crate in before dark, fine.", "Mind the edge. Push straight.", "Good. Bram needs the help." }
                    : new[] { "Mind the boards. I pour at sundown.", "Cold night. Concrete hates cold.", "No water in the rooms till this pipe's sealed." },
            };
            var fresh = lines.Where(l => !SandboxText.IsRepeat(l, m?.LastSaid(4))).ToArray();
            if (fresh.Length > 0) lines = fresh;
            string line = lines[Pick(lines.Length)];
            if (rude) line = "Watch your mouth.";
            return new NpcVerdict
            {
                Reply = "(offline) " + line,
                TrustChange = rude ? -6 : 2,
                AngerChange = rude ? 8 : 0,
                AngerAt = rude ? MotelCast.Player : "none",
                HelpChange = help && npcId != MotelCast.Rook ? 6 : 0,
            };
        }

        private static readonly (string a, string b)[] Calm =
        {
            ("Long night.", "Longer if that crate doesn't move."),
            ("Seen Otto today?", "Not since last night. Why?"),
            ("Cold's coming in.", "Then let's be done before it does."),
            ("You hear that sign buzzing?", "All night, every night."),
        };
        private static readonly (string a, string b)[] Tense =
        {
            ("You've got some nerve.", "Say that again."),
            ("Stay out of my way tonight.", "Gladly. Stay out of mine."),
            ("I know what you're up to.", "You don't know anything."),
        };
        private static readonly System.Random Rng = new();
        private static int Pick(int n) { lock (Rng) return Rng.Next(n); }

        public static AmbientVerdict Exchange(string a, string b, float tension)
        {
            if (tension >= 40)
            {
                var t = Tense[Pick(Tense.Length)];
                return new AmbientVerdict { LineA = "(offline) " + t.a, LineB = "(offline) " + t.b, AngerAToB = 4, AngerBToA = 4 };
            }
            var c = Calm[Pick(Calm.Length)];
            return new AmbientVerdict { LineA = "(offline) " + c.a, LineB = "(offline) " + c.b };
        }
    }
}
