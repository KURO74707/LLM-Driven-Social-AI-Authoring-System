using System.Collections.Generic;

namespace TeamBuilding.Social
{
    /// <summary>Evidence ids used by the cast's fact sheets (see the design doc's Clues table).</summary>
    public static class Evidence
    {
        public const string CutRope = "c1_cut_rope";
        public const string GregsPhone = "c2_gregs_phone";
        public const string Multitool = "c3_multitool";
        public const string IncidentReport = "c4_incident_report";
        public const string SamsPhoto = "c5_sams_photo";

        /// <summary>The five clues with what the player can see. Descriptions never state the solution.</summary>
        public static IReadOnlyList<ClueInfo> All() => new[]
        {
            new ClueInfo(CutRope, "Safety rope", "The trust-fall safety rope. Half of it is cut clean, the rest is torn."),
            new ClueInfo(GregsPhone, "Greg's phone", "Greg's calendar: \"Day 2: layoffs talk - Morgan, Sam, Alex, [Player]\" and \"Expense audit - Alex, private\".", revealsPlayerSecret: true),
            new ClueInfo(Multitool, "Multitool", "A multitool with frayed rope fibers in the blade, found inside a hidden snack stash."),
            new ClueInfo(IncidentReport, "Draft incident report", "Priya's HR form, written 20 minutes after the fall: \"equipment failure\". A margin note: \"spoke w/ M. beforehand\"."),
            new ClueInfo(SamsPhoto, "Sam's photo", "Sam's team-culture photo at the moment of the fall: Morgan reaching out, the rope already snapped, Alex near the anchor tree.")
        };
    }

    /// <summary>
    /// The design doc's cast, in code. Used for tests and by the editor menu that generates editable
    /// ScriptableObject assets. Designers should tune the assets, not this file.
    /// </summary>
    public static class TeamBuildingCast
    {
        public const string PlayerId = "player";

        public static NpcDefinition Morgan() => new NpcDefinition("morgan", "Morgan", "a senior analyst passed over for the player's promotion",
            "Proud, sharp, competent and cutting. Keeps score. Hates looking foolish more than anything.",
            "Become team lead. Make the player fail publicly.",
            new PersonalityTraits(pride: 5, courage: 4, agreeableness: 2, ambition: 5), status: 4,
            new[]
            {
                new HotButton("corrected_publicly", "being corrected or contradicted in front of others"),
                new HotButton("should_have_caught", "being told he should have caught Greg"),
                new HotButton("earned_promotion", "any suggestion the player earned the promotion fairly")
            },
            new[]
            {
                Fact.Always("m1_denies_push", "Sam's wrong. I never touched him."),
                new Fact("m2_priya_pulled_aside", "Priya pulled me aside right before the fall. That's why I was late.",
                    new FactRoute(minRespect: 60),
                    new FactRoute(minAnger: 75, requiresHotButton: true)),
                new Fact("m3_layoff_news", "She was telling me about the layoffs. I was on the list.",
                    new FactRoute(minTrust: 70, requiredFacts: new[] { "m2_priya_pulled_aside" }))
            },
            fearLie: "", fearMakesLie: true);

        public static NpcDefinition Sam() => new NpcDefinition("sam", "Sam", "the anxious summer intern",
            "Eager, jittery, over-apologizes, desperate for a good reference. Says yes to everything.",
            "Get on the boat. Get a good reference.",
            new PersonalityTraits(pride: 1, courage: 1, agreeableness: 5, ambition: 3), status: 1,
            new[]
            {
                new HotButton("performance_review", "any mention of performance reviews or references"),
                new HotButton("ignored", "being ignored or talked over"),
                new HotButton("left_behind", "anything about who gets left behind on the island")
            },
            new[]
            {
                Fact.Always("s1_saw_morgan", "I saw Morgan's hand reach out right before Greg fell."),
                new Fact("s2_took_photo", "I was taking a photo for the app's team culture feed when it happened.",
                    new FactRoute(minTrust: 50)),
                new Fact("s3_shows_photo", "Here, look at the photo I took. It shows the moment he fell.",
                    new FactRoute(minTrust: 65, requiredFacts: new[] { "s2_took_photo" }),
                    new FactRoute(minRespect: 65, requiredFacts: new[] { "s2_took_photo" }),
                    new FactRoute(minFear: 60))
            },
            fearLie: "Yes. Yes, whatever you say, that's what happened, I'm sure of it.", fearMakesLie: true);

        public static NpcDefinition Alex() => new NpcDefinition("alex", "Alex", "a burnt-out veteran who has outlasted four managers",
            "Dry, deadpan, does the minimum, always eating something. Allergic to enthusiasm.",
            "Bury the expense audit. Get off the island quietly.",
            new PersonalityTraits(pride: 2, courage: 3, agreeableness: 3, ambition: 1), status: 3,
            new[]
            {
                new HotButton("buzzwords", "fake enthusiasm and corporate buzzwords"),
                new HotButton("counting_snacks", "anyone counting or asking about the snacks"),
                new HotButton("expenses", "any mention of expenses, receipts or the company card")
            },
            new[]
            {
                Fact.Always("a1_alibi", "I was in my tent the whole morning. Ask anyone."),
                new Fact("a2_audit", "Fine. Greg wanted to see me about my expenses. Private meeting.",
                    new FactRoute(minTrust: 60, requiredEvidence: new[] { Evidence.GregsPhone }),
                    new FactRoute(minAnger: 80, requiredEvidence: new[] { Evidence.GregsPhone }, requiresHotButton: true)),
                new Fact("a3_confession", "I cut the rope. Halfway. He was supposed to sprain something, not... this.",
                    new FactRoute(minRespect: 60, requiredEvidence: new[] { Evidence.Multitool }, requiredFacts: new[] { "a2_audit" }),
                    new FactRoute(minFear: 80, requiredEvidence: new[] { Evidence.Multitool }, requiredFacts: new[] { "a2_audit" }))
            },
            fearLie: "Look, Sam saw Morgan push him. Why are you even asking me?", fearMakesLie: true);

        public static NpcDefinition Priya() => new NpcDefinition("priya", "Priya", "the HR business partner",
            "Calm, polished, speaks in policy. Smiles while threatening paperwork. Secretly guilty.",
            "Keep it an accident. Protect herself and the company.",
            new PersonalityTraits(pride: 3, courage: 3, agreeableness: 4, ambition: 3), status: 3,
            new[]
            {
                new HotButton("liability", "talk of liability, lawsuits or blame on the company"),
                new HotButton("company_robot", "being called a company robot or heartless"),
                new HotButton("policy_broken", "suggestions that someone broke policy")
            },
            new[]
            {
                Fact.Always("p1_accident", "It was a tragic accident. Equipment failure. I'm documenting it."),
                new Fact("p2_layoffs_planned", "There was a restructuring announcement planned for day two.",
                    new FactRoute(minTrust: 55)),
                new Fact("p3_spoke_to_morgan", "I spoke to Morgan privately right before the trust fall. About the layoffs.",
                    new FactRoute(requiredEvidence: new[] { Evidence.IncidentReport }),
                    new FactRoute(minRespect: 70))
            },
            fearLie: "I'll need to document this as a threat. This conversation is over.", fearMakesLie: true);

        /// <summary>Stretch-goal fifth NPC. Jordan cracks under fear and tells the truth.</summary>
        public static NpcDefinition Jordan() => new NpcDefinition("jordan", "Jordan", "the CEO's nephew",
            "Entitled, oblivious, always on his phone, terrified of his uncle finding out anything.",
            "Not be blamed. Tell his uncle his version first.",
            new PersonalityTraits(pride: 4, courage: 2, agreeableness: 3, ambition: 2), status: 5,
            new[]
            {
                new HotButton("useless", "being called useless or lazy"),
                new HotButton("his_phone", "anyone mentioning or touching his phone"),
                new HotButton("nepotism", "any hint he only has the job because of his uncle")
            },
            new[]
            {
                Fact.Always("j1_held_rope", "I was holding the rope perfectly. Textbook belay."),
                new Fact("j2_on_phone", "Okay, I might have checked my phone. For one second.",
                    new FactRoute(minRespect: 60),
                    new FactRoute(minFear: 60)),
                new Fact("j3_rope_felt_wrong", "The rope felt wrong before it snapped. Like it was already torn.",
                    new FactRoute(minTrust: 60, requiredFacts: new[] { "j2_on_phone" }))
            },
            fearLie: "", fearMakesLie: false);

        /// <summary>The four NPCs built first.</summary>
        public static IReadOnlyList<NpcDefinition> CoreCast() => new[] { Morgan(), Sam(), Alex(), Priya() };

        public static IReadOnlyList<NpcDefinition> FullCast() => new[] { Morgan(), Sam(), Alex(), Priya(), Jordan() };
    }
}
