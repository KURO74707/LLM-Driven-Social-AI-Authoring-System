using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    public enum RevealKind
    {
        /// <summary>The NPC tells the truth because trust, respect or evidence earned it.</summary>
        Truthful,
        /// <summary>The NPC lost their temper after a hot button and let the truth slip.</summary>
        Blurt,
        /// <summary>Fear alone opened this route, so the NPC says what the player wants to hear instead.</summary>
        FearLie
    }

    /// <summary>What an NPC may say about one fact this turn.</summary>
    public sealed class FactReveal
    {
        public Fact Fact { get; }
        public RevealKind Kind { get; }
        /// <summary>The line the LLM should paraphrase. For a fear lie this is the NPC's fear lie, not the fact.</summary>
        public string Line { get; }
        public bool IsTrue => Kind != RevealKind.FearLie;

        public FactReveal(Fact fact, RevealKind kind, string line)
        {
            Fact = fact;
            Kind = kind;
            Line = line ?? string.Empty;
        }
    }

    /// <summary>
    /// Pure code that decides which authored facts each NPC may voice. The NPC's LLM prompt only ever
    /// receives these lines, so it cannot leak the rest of the truth.
    /// </summary>
    public static class FactGate
    {
        /// <param name="hotButtonHit">The Director reported that the current event hit one of this NPC's hot buttons.</param>
        public static IReadOnlyList<FactReveal> Evaluate(SocialGraph graph, string npcId, bool hotButtonHit)
        {
            var npc = graph.GetNpc(npcId);
            var feelings = graph.TowardPlayer(npcId);
            var revealed = graph.RevealedFacts(npcId);
            var evidence = graph.ShownEvidence(npcId);
            var result = new List<FactReveal>();

            foreach (var fact in npc.Facts)
            {
                var open = fact.Routes.Where(route => IsSatisfied(route, feelings, revealed, evidence, hotButtonHit)).ToList();
                if (open.Count == 0) continue;

                if (open.Any(route => !route.IsFearOnly && !route.IsBlurt))
                    result.Add(new FactReveal(fact, RevealKind.Truthful, fact.Text));
                else if (open.Any(route => route.IsBlurt))
                    result.Add(new FactReveal(fact, RevealKind.Blurt, fact.Text));
                else if (!npc.FearMakesLie)
                    result.Add(new FactReveal(fact, RevealKind.Truthful, fact.Text));
                else if (!string.IsNullOrWhiteSpace(npc.FearLie))
                    result.Add(new FactReveal(fact, RevealKind.FearLie, npc.FearLie));
            }
            return result;
        }

        /// <summary>Records true reveals so facts that depend on them can unlock later. Fear lies unlock nothing.</summary>
        public static void Commit(SocialGraph graph, string npcId, IEnumerable<FactReveal> spoken)
        {
            foreach (var reveal in spoken ?? Enumerable.Empty<FactReveal>())
                if (reveal != null && reveal.IsTrue) graph.MarkRevealed(npcId, reveal.Fact.Id);
        }

        public static bool IsSatisfied(FactRoute route, RelationshipValues v, IReadOnlyCollection<string> revealed,
            IReadOnlyCollection<string> evidence, bool hotButtonHit)
        {
            if (route.MinTrust.HasValue && v.Trust < route.MinTrust.Value) return false;
            if (route.MinRespect.HasValue && v.Respect < route.MinRespect.Value) return false;
            if (route.MinFear.HasValue && v.Fear < route.MinFear.Value) return false;
            if (route.MinAnger.HasValue && v.Anger < route.MinAnger.Value) return false;
            if (route.RequiresHotButton && !hotButtonHit) return false;
            if (route.RequiredFacts.Any(id => !revealed.Contains(id))) return false;
            if (route.RequiredEvidence.Any(id => !evidence.Contains(id))) return false;
            return true;
        }
    }
}
