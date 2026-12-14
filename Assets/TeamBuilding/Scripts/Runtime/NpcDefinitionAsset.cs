using System;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

/// <summary>
/// Designer-facing NPC authoring: personality, agenda, hot buttons and the fact sheet, all editable in the
/// Inspector. Converts to the pure-C# <see cref="NpcDefinition"/> used by the social rules.
/// </summary>
[CreateAssetMenu(menuName = "Team Building/NPC Definition", fileName = "NPC Definition")]
public sealed class NpcDefinitionAsset : ScriptableObject
{
    [Serializable]
    public sealed class HotButtonEntry
    {
        public string id = "topic";
        [TextArea(1, 3)] public string description;
    }

    [Serializable]
    public sealed class RouteEntry
    {
        [Tooltip("-1 ignores this value. Otherwise the NPC's value toward the player must be at least this.")]
        [Range(-1, 100)] public float minTrust = -1;
        [Range(-1, 100)] public float minRespect = -1;
        [Range(-1, 100)] public float minFear = -1;
        [Range(-1, 100)] public float minAnger = -1;
        [Tooltip("Evidence ids that must have been shown to this NPC.")]
        public string[] requiredEvidence = Array.Empty<string>();
        [Tooltip("Fact ids this NPC must already have revealed.")]
        public string[] requiredFacts = Array.Empty<string>();
        [Tooltip("Anger blurt: the current event must hit one of this NPC's hot buttons.")]
        public bool requiresHotButton;

        public FactRoute ToRoute() => new FactRoute(
            minTrust >= 0 ? minTrust : (float?)null,
            minRespect >= 0 ? minRespect : (float?)null,
            minFear >= 0 ? minFear : (float?)null,
            minAnger >= 0 ? minAnger : (float?)null,
            requiredEvidence, requiredFacts, requiresHotButton);
    }

    [Serializable]
    public sealed class FactEntry
    {
        public string id = "fact";
        [TextArea(2, 4)] public string text;
        [Tooltip("Any one route unlocks the fact. An empty route (all -1, nothing required) means always available.")]
        public RouteEntry[] routes = { new RouteEntry() };

        public Fact ToFact() => new Fact(id, text, (routes ?? Array.Empty<RouteEntry>()).Where(r => r != null).Select(r => r.ToRoute()).ToArray());
    }

    [Header("Identity")]
    [Tooltip("Stable, unique id. 'player' is reserved.")]
    public string id = "npc";
    public string displayName = "NPC";
    public string role;
    [TextArea(3, 8)] public string persona;
    [TextArea(2, 4)] public string agenda;

    [Header("Personality (1-5) and standing")]
    [Range(1, 5)] public int pride = 3;
    [Range(1, 5)] public int courage = 3;
    [Range(1, 5)] public int agreeableness = 3;
    [Range(1, 5)] public int ambition = 3;
    [Tooltip("Standing in the group. Higher-status NPCs sway others at the campfire.")]
    [Range(1, 5)] public int status = 3;

    [Header("Starting feelings toward the player")]
    [Range(0, 100)] public float startTrust = 50;
    [Range(0, 100)] public float startRespect = 50;
    [Range(0, 100)] public float startFear = 0;
    [Range(0, 100)] public float startAnger = 10;

    [Header("What provokes them")]
    public HotButtonEntry[] hotButtons = Array.Empty<HotButtonEntry>();

    [Header("Fact sheet")]
    public FactEntry[] facts = Array.Empty<FactEntry>();
    [TextArea(2, 4)]
    [Tooltip("Said instead of a fact that only fear would unlock. Empty means they clam up.")]
    public string fearLie;
    [Tooltip("Off for NPCs who crack under fear and tell the truth.")]
    public bool fearMakesLie = true;

    public RelationshipValues StartingFeelings => new RelationshipValues(startTrust, startRespect, startFear, startAnger);

    public NpcDefinition ToDefinition() => new NpcDefinition(id, displayName, role, persona, agenda,
        new PersonalityTraits(pride, courage, agreeableness, ambition), status,
        (hotButtons ?? Array.Empty<HotButtonEntry>()).Where(h => h != null && !string.IsNullOrWhiteSpace(h.id)).Select(h => new HotButton(h.id, h.description)),
        (facts ?? Array.Empty<FactEntry>()).Where(f => f != null && !string.IsNullOrWhiteSpace(f.id)).Select(f => f.ToFact()),
        fearLie, fearMakesLie);

    /// <summary>Copies a code-defined NPC into this asset. Used by the editor's sample-cast generator.</summary>
    public void CopyFrom(NpcDefinition npc)
    {
        id = npc.Id;
        displayName = npc.DisplayName;
        role = npc.Role;
        persona = npc.Persona;
        agenda = npc.Agenda;
        pride = npc.Traits.Pride;
        courage = npc.Traits.Courage;
        agreeableness = npc.Traits.Agreeableness;
        ambition = npc.Traits.Ambition;
        status = npc.Status;
        hotButtons = npc.HotButtons.Select(h => new HotButtonEntry { id = h.Id, description = h.Description }).ToArray();
        facts = npc.Facts.Select(f => new FactEntry
        {
            id = f.Id,
            text = f.Text,
            routes = f.Routes.Select(r => new RouteEntry
            {
                minTrust = r.MinTrust ?? -1,
                minRespect = r.MinRespect ?? -1,
                minFear = r.MinFear ?? -1,
                minAnger = r.MinAnger ?? -1,
                requiredEvidence = r.RequiredEvidence.ToArray(),
                requiredFacts = r.RequiredFacts.ToArray(),
                requiresHotButton = r.RequiresHotButton
            }).ToArray()
        }).ToArray();
        fearLie = npc.FearLie;
        fearMakesLie = npc.FearMakesLie;
    }

    private void OnValidate()
    {
        try { ToDefinition(); }
        catch (ArgumentException ex) { Debug.LogWarning($"[NPC DEFINITION] {name}: {ex.Message}", this); }
    }
}
