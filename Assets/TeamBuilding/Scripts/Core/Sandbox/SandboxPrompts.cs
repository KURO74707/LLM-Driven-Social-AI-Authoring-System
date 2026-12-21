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
        public static string NpcSystem(SandboxState s, string npcId, string doingNow)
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
            sb.AppendLine("Anger: " + string.Join(", ", m.AngerAt.Where(kv => kv.Value >= 10).Select(kv => $"{MotelCast.NameOf(kv.Key)} {kv.Value:0}")).DefaultIfBlank("nobody"));
            var share = SandboxRules.Shareable(npcId, s).ToList();
            var hide = SandboxRules.Hidden(npcId, s).ToList();
            if (share.Count > 0) sb.AppendLine("You may admit this if asked well: " + string.Join(" ", share.Select(x => x.Truth)));
            if (hide.Count > 0) sb.AppendLine("Hide this, deny or deflect, never invent details: " + string.Join(" ", hide.Select(x => x.Cover)));
            if (s.CrateOpen) sb.AppendLine("The crate has split open: Otto's body is inside it. Everyone knows now.");
            if (m.Memory.Count > 0) sb.AppendLine("You recently heard: " + string.Join(" | ", m.Memory));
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
        public static string AmbientSystem(SandboxState s, string a, string b)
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
            string line = npcId switch
            {
                MotelCast.Bram => help ? "Then grab a side. This thing won't move with one man." : "Rook says it's machine parts. Either help or step aside.",
                MotelCast.Juno => help ? "Push it yourself if you care so much." : "Office is closed. Otto went to town, if you must know.",
                MotelCast.Rook => help ? "Me? Bad back. But you look strong." : "Just a guest, friend. Don't worry about room 4.",
                _ => help ? "If it gets that crate in before dark, fine." : "Mind the boards. I pour at sundown.",
            };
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

        public static AmbientVerdict Exchange(string a, string b, float tension) => tension >= 40
            ? new AmbientVerdict { LineA = "(offline) You've got some nerve.", LineB = "(offline) Say that again.", AngerAToB = 4, AngerBToA = 4 }
            : new AmbientVerdict { LineA = "(offline) Long night.", LineB = "(offline) Longer if that crate doesn't move." };
    }
}
