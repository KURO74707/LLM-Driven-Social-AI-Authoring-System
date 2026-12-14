using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>Authored personality axes, each 1-5. They never change during play; they scale how the Director's deltas land.</summary>
    [Serializable]
    public struct PersonalityTraits
    {
        public int Pride;
        public int Courage;
        public int Agreeableness;
        public int Ambition;

        public PersonalityTraits(int pride, int courage, int agreeableness, int ambition)
        {
            Pride = ClampTrait(pride);
            Courage = ClampTrait(courage);
            Agreeableness = ClampTrait(agreeableness);
            Ambition = ClampTrait(ambition);
        }

        public static PersonalityTraits Average => new PersonalityTraits(3, 3, 3, 3);

        public static int ClampTrait(int value) => Math.Max(1, Math.Min(5, value));
    }

    /// <summary>A topic that provokes an NPC. The Director reports when a new event hits one.</summary>
    [Serializable]
    public sealed class HotButton
    {
        public string Id { get; }
        public string Description { get; }

        public HotButton(string id, string description)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A hot button needs an id.", nameof(id));
            Id = id;
            Description = description ?? string.Empty;
        }
    }

    /// <summary>Authored, immutable description of one NPC. Runtime feelings live in <see cref="SocialGraph"/>.</summary>
    public sealed class NpcDefinition
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Role { get; }
        public string Persona { get; }
        public string Agenda { get; }
        public PersonalityTraits Traits { get; }
        /// <summary>Standing in the group, 1-5. Higher-status NPCs sway others' opinions.</summary>
        public int Status { get; }
        public IReadOnlyList<HotButton> HotButtons { get; }
        public IReadOnlyList<Fact> Facts { get; }
        /// <summary>What the NPC says instead of a fact that only fear would unlock. Empty means they refuse to talk.</summary>
        public string FearLie { get; }
        /// <summary>When false, fear makes this NPC tell the truth instead of lying (for example, a coward who cracks).</summary>
        public bool FearMakesLie { get; }

        public NpcDefinition(string id, string displayName, string role, string persona, string agenda,
            PersonalityTraits traits, int status, IEnumerable<HotButton> hotButtons, IEnumerable<Fact> facts,
            string fearLie, bool fearMakesLie = true)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("An NPC needs an id.", nameof(id));
            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            Role = role ?? string.Empty;
            Persona = persona ?? string.Empty;
            Agenda = agenda ?? string.Empty;
            Traits = traits;
            Status = Math.Max(1, Math.Min(5, status));
            HotButtons = (hotButtons ?? Enumerable.Empty<HotButton>()).ToList().AsReadOnly();
            Facts = (facts ?? Enumerable.Empty<Fact>()).ToList().AsReadOnly();
            FearLie = fearLie ?? string.Empty;
            FearMakesLie = fearMakesLie;

            var hotIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var button in HotButtons)
                if (!hotIds.Add(button.Id)) throw new ArgumentException($"{id} has duplicate hot button '{button.Id}'.");
            var factIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fact in Facts)
                if (!factIds.Add(fact.Id)) throw new ArgumentException($"{id} has duplicate fact '{fact.Id}'.");
            foreach (var fact in Facts)
                foreach (var route in fact.Routes)
                    foreach (var required in route.RequiredFacts)
                        if (!factIds.Contains(required))
                            throw new ArgumentException($"{id}'s fact '{fact.Id}' requires unknown fact '{required}'.");
        }

        /// <summary>The same person with a different fact sheet (e.g. Day 0, before anything happened).</summary>
        public NpcDefinition WithFacts(IEnumerable<Fact> facts, string fearLie = null) => new NpcDefinition(Id, DisplayName, Role, Persona, Agenda,
            Traits, Status, HotButtons, facts, fearLie ?? FearLie, FearMakesLie);

        public bool HasHotButton(string hotButtonId) => HotButtons.Any(button => button.Id == hotButtonId);
    }
}
