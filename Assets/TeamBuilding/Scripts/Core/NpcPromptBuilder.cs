using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TeamBuilding.Social
{
    /// <summary>
    /// Builds the system prompt for one NPC's reply. The prompt contains only the facts the gate allows,
    /// so the model can perform the truth but never decide or leak it.
    /// </summary>
    public static class NpcPromptBuilder
    {
        public static string Build(SocialGraph graph, string npcId, IReadOnlyList<FactReveal> allowed, string hotButtonHit,
            Willingness? jobWillingness, string playerName)
        {
            var npc = graph.GetNpc(npcId);
            var v = graph.TowardPlayer(npcId);
            string lead = string.IsNullOrWhiteSpace(playerName) ? "the acting team lead" : playerName + ", the acting team lead";
            var sb = new StringBuilder();
            sb.AppendLine($"You are {npc.DisplayName}, {npc.Role}. You are stranded on an island with your coworkers after your manager Greg died during a trust fall. The player is {lead}.");
            sb.AppendLine("PERSONALITY: " + npc.Persona);
            sb.AppendLine("PRIVATE AGENDA (never state it outright): " + npc.Agenda);
            sb.AppendLine("HOW YOU FEEL ABOUT THE PLAYER (never say numbers): " + Describe(v));
            foreach (var other in graph.Npcs.Where(n => n.Id != npcId))
                sb.AppendLine($"HOW YOU FEEL ABOUT {other.DisplayName.ToUpperInvariant()}: " + Describe(graph.Get(npcId, other.Id)));
            if (!string.IsNullOrEmpty(hotButtonHit))
            {
                var button = npc.HotButtons.FirstOrDefault(b => b.Id == hotButtonHit);
                sb.AppendLine("THAT HIT A NERVE: " + (button?.Description ?? hotButtonHit) + ". Let it show.");
            }

            sb.AppendLine();
            sb.AppendLine("WHAT YOU MAY SAY ABOUT GREG'S DEATH. These are the ONLY facts you can share. Never invent other facts, clues, alibis or confessions.");
            if (allowed == null || allowed.Count == 0) sb.AppendLine("- Nothing yet. Deflect, change the subject, or refuse.");
            else
                foreach (var reveal in allowed)
                {
                    switch (reveal.Kind)
                    {
                        case RevealKind.Truthful: sb.AppendLine("- (you are willing to say this) " + reveal.Line); break;
                        case RevealKind.Blurt: sb.AppendLine("- (you are too angry to hold this back; it slips out) " + reveal.Line); break;
                        case RevealKind.FearLie: sb.AppendLine("- (you are scared, so you say this instead of the truth) " + reveal.Line); break;
                    }
                }

            if (jobWillingness.HasValue)
            {
                sb.AppendLine();
                switch (jobWillingness.Value)
                {
                    case Willingness.Help: sb.AppendLine("ON THE CURRENT JOB: you are willing to help. Choose push."); break;
                    case Willingness.Reluctant: sb.AppendLine("ON THE CURRENT JOB: you help, but slowly and with complaints. Choose push and grumble."); break;
                    default: sb.AppendLine("ON THE CURRENT JOB: you refuse for now. Choose idle or avoid and say why."); break;
                }
            }

            sb.AppendLine();
            sb.AppendLine("TONE: dark office comedy. People act like it's a normal workday although it isn't. Be specific and in character.");
            sb.AppendLine("Reply with ONE short sentence, at most 20 words. Only speak for yourself. Never describe other people's actions as completed.");
            sb.Append("Return ONLY JSON with action_type (push, avoid, attack, idle or null), action (3-8 words) and dialogue.");
            return sb.ToString();
        }

        public static string Describe(RelationshipValues v) =>
            $"trust {Level(v.Trust)}, respect {Level(v.Respect)}, fear {Level(v.Fear)}, anger {Level(v.Anger)}";

        private static string Level(float value) =>
            value >= 80 ? "very high" : value >= 60 ? "high" : value >= 40 ? "moderate" : value >= 20 ? "low" : "very low";
    }
}
