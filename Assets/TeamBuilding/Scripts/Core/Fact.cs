using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>
    /// One authored piece of the truth an NPC can say. The LLM never invents facts; code decides which ones
    /// an NPC may voice this turn, and the LLM only phrases them.
    /// </summary>
    public sealed class Fact
    {
        public string Id { get; }
        /// <summary>What the NPC says when revealing it, written as a line the LLM should paraphrase.</summary>
        public string Text { get; }
        /// <summary>Any one satisfied route unlocks the fact. A fact with no routes is never revealed.</summary>
        public IReadOnlyList<FactRoute> Routes { get; }

        public Fact(string id, string text, params FactRoute[] routes)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A fact needs an id.", nameof(id));
            Id = id;
            Text = text ?? string.Empty;
            Routes = (routes ?? Array.Empty<FactRoute>()).ToList().AsReadOnly();
        }

        /// <summary>A fact the NPC says from the start (their cover story or sincere belief).</summary>
        public static Fact Always(string id, string text) => new Fact(id, text, FactRoute.Always());
    }

    /// <summary>
    /// One way to unlock a fact. All conditions in a route must hold: minimum values toward the player,
    /// evidence shown to this NPC, facts this NPC already revealed, and optionally a hot button hit this turn.
    /// </summary>
    public sealed class FactRoute
    {
        public float? MinTrust { get; }
        public float? MinRespect { get; }
        public float? MinFear { get; }
        public float? MinAnger { get; }
        public IReadOnlyList<string> RequiredEvidence { get; }
        public IReadOnlyList<string> RequiredFacts { get; }
        /// <summary>Anger blurts need the player to hit one of this NPC's hot buttons in the current event.</summary>
        public bool RequiresHotButton { get; }

        public FactRoute(float? minTrust = null, float? minRespect = null, float? minFear = null, float? minAnger = null,
            IEnumerable<string> requiredEvidence = null, IEnumerable<string> requiredFacts = null, bool requiresHotButton = false)
        {
            MinTrust = minTrust;
            MinRespect = minRespect;
            MinFear = minFear;
            MinAnger = minAnger;
            RequiredEvidence = (requiredEvidence ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            RequiredFacts = (requiredFacts ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            RequiresHotButton = requiresHotButton;
        }

        public static FactRoute Always() => new FactRoute();

        /// <summary>True when fear is the only feeling this route depends on, so the answer may be a fear lie.</summary>
        public bool IsFearOnly => MinFear.HasValue && !MinTrust.HasValue && !MinRespect.HasValue && !MinAnger.HasValue;

        /// <summary>True when the route is an anger blurt.</summary>
        public bool IsBlurt => RequiresHotButton && MinAnger.HasValue;
    }
}
