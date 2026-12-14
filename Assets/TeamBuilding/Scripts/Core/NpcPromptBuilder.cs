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
        public const string AfterDeathSituation = "You are stranded on an island with your coworkers after your manager Greg died during a trust fall.";
        public const string ArrivalSituation = "You just arrived on a small island with your coworkers for a team-building retreat organized by your manager Greg. Nothing bad has happened. Nobody knows what tomorrow brings.";

        public const string DefaultScene = "Day 1, morning. Everyone is standing around the camp on the beach, still in shock. Nobody has started any work yet.";

        public static string Build(SocialGraph graph, string npcId, IReadOnlyList<FactReveal> allowed, string hotButtonHit,
            Willingness? jobWillingness, string playerName, string scene = null, IReadOnlyList<string> allowedActions = null,
            string situation = null)
        {
            var npc = graph.GetNpc(npcId);
            var v = graph.TowardPlayer(npcId);
            string lead = string.IsNullOrWhiteSpace(playerName) ? "the acting team lead" : playerName + ", the acting team lead";
            var sb = new StringBuilder();
            sb.AppendLine($"You are {npc.DisplayName}, {npc.Role}. {(string.IsNullOrWhiteSpace(situation) ? AfterDeathSituation : situation)} The player is {lead}.");
            sb.AppendLine("SCENE RIGHT NOW: " + (string.IsNullOrWhiteSpace(scene) ? DefaultScene : scene));
            sb.AppendLine("PERSONALITY: " + npc.Persona);
            sb.AppendLine("PRIVATE AGENDA (subtext only): " + npc.Agenda);
            sb.AppendLine("The agenda shapes what you push for, dodge and hint at. You NEVER say it out loud, never announce schemes or plans against anyone, and never admit hostile motives, least of all to the team lead, who is technically your boss. Real coworkers hide their agendas behind normal small talk, deflection and passive-aggression.");
            sb.AppendLine("HOW YOU FEEL ABOUT THE PLAYER (never say numbers): " + Describe(v));
            foreach (var other in graph.Npcs.Where(n => n.Id != npcId))
                sb.AppendLine($"HOW YOU FEEL ABOUT {other.DisplayName.ToUpperInvariant()}: " + Describe(graph.Get(npcId, other.Id)));
            if (graph.KnowsPlayerSecret(npcId))
                sb.AppendLine("YOU KNOW: the team lead was on Greg's layoff list too, so they had a motive. Use it if it suits you.");
            if (!string.IsNullOrEmpty(hotButtonHit))
            {
                var button = npc.HotButtons.FirstOrDefault(b => b.Id == hotButtonHit);
                sb.AppendLine("THAT HIT A NERVE: " + (button?.Description ?? hotButtonHit) + ". Let it show.");
            }

            sb.AppendLine();
            sb.AppendLine("THE ONLY FACTS YOU MAY SHARE about Greg, work and anything that happened. Never invent other facts, clues, alibis, plans or confessions.");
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

            sb.AppendLine();
            sb.AppendLine("Only describe what you are doing in the scene above. Do not invent tasks, data, plans or activities that are not in the scene.");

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
            var actions = (allowedActions ?? new[] { NpcAction.Idle }).ToList();
            if (actions.Count == 0) sb.AppendLine("PHYSICAL ACTION: action_type must be JSON null.");
            else sb.AppendLine("PHYSICAL ACTION: choose action_type from " + string.Join(", ", actions) + ", or JSON null to keep doing what you're doing. Talking is not an action: for an ordinary reply, choose null."
                + (actions.Contains(NpcAction.Attack) ? " attack means shoving them; only do it if you are truly furious and say so." : ""));
            sb.Append("Return ONLY JSON with action_type, action (3-8 words describing your body language or movement) and dialogue.");
            return sb.ToString();
        }

        public static string Describe(RelationshipValues v) =>
            $"trust {Level(v.Trust)}, respect {Level(v.Respect)}, fear {Level(v.Fear)}, anger {Level(v.Anger)}";

        private static string Level(float value) =>
            value >= 80 ? "very high" : value >= 60 ? "high" : value >= 40 ? "moderate" : value >= 20 ? "low" : "very low";
    }
}
