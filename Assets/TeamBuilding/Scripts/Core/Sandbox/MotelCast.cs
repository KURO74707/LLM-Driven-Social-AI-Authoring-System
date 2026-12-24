using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social.Sandbox
{
    /// <summary>How the player gets an NPC's phone number.</summary>
    public enum NumberRule
    {
        KnownAtStart,   // printed on the key card (Juno, front desk)
        Pickup,         // a business card in the world (Mae)
        Trust,          // they give it once they trust you (Bram)
        Trade           // only for leverage or a lot of trust (Rook)
    }

    /// <summary>One NPC of the motel sandbox. Authored truth: the LLM only phrases it.</summary>
    public sealed class CastMember
    {
        public string Id, Name, ColorHex, Role, Personality, Goal, PublicStory, Persuade, Buttons;
        /// <summary>Small things on their mind. One is offered per reply so lines don't repeat.</summary>
        public string[] Smalltalk = new string[0];
        public float StartTrust, StartWill;
        public NumberRule Number;
        public float NumberTrust = 60f;
    }

    /// <summary>
    /// A hidden piece of the conspiracy. The owner may admit it only when code allows:
    /// enough trust, or enough evidence found (leverage) with at least <see cref="LeverageTrust"/>.
    /// </summary>
    public sealed class SecretDef
    {
        public string Id, Owner, Title, Truth, Cover;
        public float TrustToShare = 75f;
        public string[] LeverageClues = new string[0];
        public float LeverageTrust = 25f;
        public string RequiresSecret;   // another secret that must be found first
    }

    /// <summary>Something the player can inspect in the scene (E).</summary>
    public sealed class ClueDef
    {
        public string Id, Title, Text;
        public string GivesNumberOf;    // picking it up adds this NPC's number to the phone
    }

    /// <summary>The motel cast, secrets and clues (Dec 20-21 design with Emily).</summary>
    public static class MotelCast
    {
        public const string Player = "player";
        public const string Bram = "bram", Juno = "juno", Rook = "rook", Mae = "mae";
        public const string OttoInCrate = "rook_crated";

        public const string Setting =
            "A small run-down roadside motel at dusk. Otto, the owner, has not been seen since last night. " +
            "Mae is pouring concrete into a pipe repair pit in the courtyard before dark. " +
            "Bram is trying to push a heavy wooden crate from outside room 4 to the pit; it needs at least two people. " +
            "The player is a traveller who just arrived and wants a room for the night.";

        public static readonly IReadOnlyList<CastMember> All = new[]
        {
            new CastMember
            {
                Id = Bram, Name = "Bram", Smalltalk = new[] { "his bad shoulder from hauling the crate", "the broken ice machine he keeps fixing", "his kid's school play he's missing tonight", "the tools in the shed he paid for himself", "the weather turning cold after dark", "Otto calling him lazy last week" }, ColorHex = "#4F7CA8", Role = "the motel handyman",
                Personality = "earnest, stubborn, proud of hard work, bad at lying, hates being called a thief",
                Goal = "get the crate into the pipe pit before Mae pours, because Rook promised him $200 for it",
                PublicStory = "Rook told him the crate is old machine parts Otto wanted buried. Otto owes Bram three weeks of pay. Bram noticed the office camera light was off last night. He jokes the crate is heavier than any machine parts he's ever moved.",
                Persuade = "honest help, respect for his work, the promise of getting paid",
                Buttons = "being accused of stealing, people who watch and don't help",
                StartTrust = 50, StartWill = 100, Number = NumberRule.Trust, NumberTrust = 60
            },
            new CastMember
            {
                Id = Juno, Name = "Juno", Smalltalk = new[] { "the radio in the office only gets one station", "guests who steal towels", "a trucker who tried to pay in lottery tickets", "her night class she keeps skipping", "the VACANCY sign buzzing all night", "how the coffee machine has been broken since summer" }, ColorHex = "#B5524A", Role = "the front desk clerk",
                Personality = "sharp, petty, guarded, gossips about everyone but gives nothing away about herself",
                Goal = "keep people out of the office and keep the books looking clean",
                PublicStory = "Says Otto drove to town last night. Thinks Bram snoops around the office. Finds Rook smug.",
                Persuade = "anything that makes the evening quiet and gets people away from the office faster",
                Buttons = "being accused of stealing, people touching the desk, Rook acting like he owns the place",
                StartTrust = 40, StartWill = 15, Number = NumberRule.KnownAtStart
            },
            new CastMember
            {
                Id = Rook, Name = "Rook", Smalltalk = new[] { "the vending machine that eats coins", "a horse race on the radio he bet on", "his 'business ideas'", "how quiet the highway is tonight", "getting a cheap room for the traveller if they're nice", "Juno's bad coffee" }, ColorHex = "#7A5A9E", Role = "a long-stay guest in room 4",
                Personality = "charming, lazy, smooth talker, deflects with jokes, turns nasty when cornered",
                Goal = "get the crate buried tonight before anyone opens it, without lifting it himself",
                PublicStory = "Calls Otto an old friend. Is months behind on rent. Keeps room 4's door pulled to and says the mess inside is just him being a slob.",
                Persuade = "flattery, anything that gets the crate buried sooner",
                Buttons = "questions about room 4, the crate or Otto; being told to work",
                StartTrust = 45, StartWill = 0, Number = NumberRule.Trade, NumberTrust = 70
            },
            new CastMember
            {
                Id = Mae, Name = "Mae", Smalltalk = new[] { "the concrete setting wrong if it gets cold", "her crew quitting on her", "her truck's bad transmission", "how Otto always paid late", "the burst pipe flooding the rooms", "her back after twenty years of pours" }, ColorHex = "#C9A23A", Role = "the concrete contractor",
                Personality = "tired perfectionist, blunt, practical, wants the job done right and done tonight",
                Goal = "finish the pour before dark and finally get paid",
                PublicStory = "Otto has not paid her in two months. The pit is over a burst water pipe; no water in the rooms until it is sealed. Her pump tower parts came last week and are already unpacked; she isn't expecting any crate.",
                Persuade = "anything that gets the pour done on time, respect for her craft",
                Buttons = "people standing on her boards, being rushed, people slacking",
                StartTrust = 45, StartWill = 35, Number = NumberRule.Pickup
            },
        };

        public static readonly IReadOnlyList<SecretDef> Secrets = new[]
        {
            new SecretDef
            {
                Id = "bram_keys", Owner = Bram, Title = "Bram took Otto's keys",
                Truth = "This morning you found Otto's keys on the floor of room 4 and pocketed them. You meant to take your tools and some of what you're owed before Otto fires you.",
                Cover = "You have something in your pocket you don't want to talk about.",
                TrustToShare = 65, LeverageClues = new[] { "room4_door" }, LeverageTrust = 40
            },
            new SecretDef
            {
                Id = "juno_cash_rooms", Owner = Juno, Title = "Juno rents rooms for cash",
                Truth = "You rent rooms off the books for cash and keep the money. Last night at 11:40 you checked in a cash guest to room 2. Otto had started asking why occupancy didn't add up.",
                Cover = "Something about the guest log and last night's check-ins.",
                TrustToShare = 70, LeverageClues = new[] { "receipt_book" }, LeverageTrust = 30
            },
            new SecretDef
            {
                Id = "juno_wiped_tape", Owner = Juno, Title = "Juno wiped the camera tape",
                Truth = "You erased last night's camera recording from 11:30 to 11:50 to hide the cash check-in. It also erased whatever happened at room 4 then. Rook knows you did it.",
                Cover = "Something about the office camera last night.",
                TrustToShare = 80, LeverageClues = new[] { "office_camera", "receipt_book" }, LeverageTrust = 30
            },
            new SecretDef
            {
                Id = "rook_fight", Owner = Rook, Title = "Rook fought Otto in room 4",
                Truth = "Last night Otto came to room 4 to throw you out over rent. You fought, he fell and hit his head on the dresser, and he died.",
                Cover = "What happened in room 4 last night.",
                TrustToShare = 95, LeverageClues = new[] { "room4_door", "office_camera" }, LeverageTrust = 35
            },
            new SecretDef
            {
                Id = OttoInCrate, Owner = Rook, Title = "Otto is in the crate",
                Truth = "You nailed Otto's body into the crate, took his wallet, and paid Bram and Mae with his cash to bury it in the pit tonight.",
                Cover = "What is in the crate.",
                TrustToShare = 101, RequiresSecret = "rook_fight", LeverageClues = new[] { "crate_label" }, LeverageTrust = 30
            },
            new SecretDef
            {
                Id = "mae_paid", Owner = Mae, Title = "Rook is paying Mae",
                Truth = "Rook paid you in cash tonight to pour the pit before dark and not ask what goes in it. The bills came out of a wallet that wasn't his. You suspect something but you need the money.",
                Cover = "Who is paying you tonight.",
                TrustToShare = 60, LeverageClues = new[] { "sedan" }, LeverageTrust = 101
            },
        };

        public static readonly IReadOnlyList<ClueDef> Clues = new[]
        {
            new ClueDef { Id = "office_camera", Title = "Office camera", Text = "The camera's light is dead. On the recorder inside, last night 11:30 to 11:50 is blank." },
            new ClueDef { Id = "receipt_book", Title = "Receipt book", Text = "Cash receipts for room 2, last night 11:40. Room 2 isn't in the guest log." },
            new ClueDef { Id = "sedan", Title = "Dusty sedan", Text = "A room 2 key tag on the dash. A cash guest that isn't on the books. Under the seat: an empty envelope marked OTTO." },
            new ClueDef { Id = "room4_door", Title = "Room 4 door", Text = "Not quite shut, the lock splintered, a dark smear on the frame wiped badly. Through the gap, by a crooked bedside lamp: pillows on the floor, drawers hanging out, something broken by the dresser." },
            // Crate hints (Dec 21, Emily): nothing says "body" outright; the player has to put it together.
            new ClueDef { Id = "crate_nails", Title = "Crate nails", Text = "Bent, mismatched nails, half of them hammered in crooked. Somebody closed this in a hurry." },
            new ClueDef { Id = "crate_label", Title = "Crate label", Text = "Handwritten: MAE - TOWER PARTS. Loopy capitals, the R slanted hard to the right." },
            new ClueDef { Id = "room4_nails", Title = "Loose nails", Text = "Bent nails scattered by room 4's door. The same mismatched mix as on the crate." },
            new ClueDef { Id = "guest_log", Title = "Guest log", Text = "Room 4, long stay: Rook signed it himself. Loopy capitals, the R slanted hard to the right." },
            new ClueDef { Id = "otto_pickup", Title = "Otto's pickup", Text = "Otto's truck. Engine cold, dust on the windshield. If he drove to town, he didn't take it. No key ring inside." },
            new ClueDef { Id = "mae_card", Title = "Business card", Text = "Mae Ortiz, Pools and Concrete. You now have her number.", GivesNumberOf = Mae },
        };

        public static CastMember Get(string id) => All.FirstOrDefault(c => c.Id == id);
        public static SecretDef Secret(string id) => Secrets.FirstOrDefault(s => s.Id == id);
        public static ClueDef Clue(string id) => Clues.FirstOrDefault(c => c.Id == id);
        public static IEnumerable<SecretDef> SecretsOf(string npcId) => Secrets.Where(s => s.Owner == npcId);
        public static string NameOf(string id) => id == Player ? "the traveller" : Get(id)?.Name ?? id;
    }
}
