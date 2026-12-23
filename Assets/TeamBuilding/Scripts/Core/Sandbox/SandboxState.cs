using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social.Sandbox
{
    /// <summary>Tunable numbers for the motel sandbox. Runtime exposes a copy in the Inspector.</summary>
    [Serializable]
    public sealed class SandboxTuning
    {
        public float TalkRadius = 8f;          // speaking out loud: heard clearly
        public float MuffledRadius = 14f;      // beyond this: "..."
        public float WhisperRadius = 1.8f;     // Shift+Enter
        public int MaxLineChars = 160;         // ~2 lines, player and NPC
        public float MaxDeltaPerTurn = 15f;
        public float HelpThreshold = 60f;      // willingness to push the crate
        public float HelpQuitAnger = 55f;      // anger at Bram/helpers that makes a helper walk off
        public float ArgueAnger = 55f;         // walks over and argues
        public float ShoveAnger = 75f;         // shoves
        public float SabotageAnger = 85f;      // sabotages the crate (anger at Bram or at the player who's helping)
        public float AngerDecayPerSecond = .12f;
        public float WillDecayPerSecond = .02f;
        public float ShoveCooldown = 25f;
        public float AmbientTalkInterval = 30f; // seconds between NPC-NPC chats when the model is free
        // Crate pacing (Dec 21, Emily): Bram alone inches it and stops to breathe; two push slowly with pauses;
        // three push steadily and reach the pit well before sunset.
        public float CratePushSpeedOne = .05f;  // m/s while one person shoves
        public float CratePushSpeedTwo = .16f;  // m/s while two shove
        public float CratePushSpeedMore = .38f; // m/s with three or more, no pauses
        public float PushBurstOne = 1.0f;       // seconds of shoving per cycle, one pusher
        public float PushBurstTwo = 2.4f;       // seconds of shoving per cycle, two pushers
        public float PushCycle = 4.5f;          // seconds per shove + catch-your-breath cycle
        public float DoorClearDistance = 1.4f;  // metres the crate must move before room 3's door is free
        public float SabotagePushBack = .15f;   // m/s backwards per saboteur
        // Dec 23 (Emily): pushing is harder. Two can clear room 3's door, but the open lot needs three;
        // and helpers don't stay for free: they tire, or walk off when they're annoyed with you.
        public bool LotNeedsThree = true;       // past DoorClearDistance, two pushers only rock it like one
        public float HelperStamina = 40f;       // seconds of pushing before a helper stops (Bram rests, others need asking back)
        public float BramRestSeconds = 14f;     // Bram catches his breath, then goes back on his own
        public float TiredWill = 45f;           // a tired helper's willingness drops to this (below HelpThreshold)
        public int CrateDamageToOpen = 3;       // sabotage hits before the crate splits open
        public int MemoryLines = 6;
    }

    /// <summary>What one NPC feels and knows right now.</summary>
    public sealed class NpcMind
    {
        public readonly string Id;
        public float Trust;                       // toward the player, 0-100
        public float Will;                        // willingness to help push, 0-100
        public readonly Dictionary<string, float> AngerAt = new(); // toward the player and each NPC, 0-100
        public bool PlayerHasNumber;
        public readonly List<string> Memory = new(); // recent things they heard or saw, newest last
        public float LastShoveTime = -999f;
        public float PushSeconds;                 // pushing since they last rested
        public float RestUntil = -999f;           // not helping before this time (tired)
        public bool Tired;                        // stopped pushing from tiredness; a friendly ask brings them back
        public readonly List<string> Said = new();       // this NPC's own recent lines, newest last (to avoid repeats)
        public readonly List<string> WithPlayer = new(); // recent exchange with the traveller, newest last

        public NpcMind(CastMember c)
        {
            Id = c.Id;
            Trust = c.StartTrust;
            Will = c.StartWill;
            PlayerHasNumber = c.Number == NumberRule.KnownAtStart;
            AngerAt[MotelCast.Player] = 0;
            foreach (var o in MotelCast.All) if (o.Id != c.Id) AngerAt[o.Id] = 0;
            // Authored starting tensions.
            if (c.Id == MotelCast.Juno) { AngerAt[MotelCast.Bram] = 25; AngerAt[MotelCast.Rook] = 20; }
            if (c.Id == MotelCast.Mae) AngerAt[MotelCast.Rook] = 10;
            if (c.Id == MotelCast.Bram) AngerAt[MotelCast.Juno] = 10;
        }

        /// <summary>This NPC's last few lines, newest last.</summary>
        public IEnumerable<string> LastSaid(int count) => Said.Skip(Math.Max(0, Said.Count - count));

        /// <summary>Remember a line this NPC just said (keeps the last 6).</summary>
        public void Spoke(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            Said.Add(line);
            while (Said.Count > 6) Said.RemoveAt(0);
        }

        /// <summary>Remember one turn of talk with the traveller (keeps the last 8 lines).</summary>
        public void TalkedWithPlayer(string who, string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            WithPlayer.Add($"{who}: {line}");
            while (WithPlayer.Count > 8) WithPlayer.RemoveAt(0);
        }

        public float Anger(string at) => AngerAt.TryGetValue(at ?? "", out var a) ? a : 0f;
        public float MaxAnger => AngerAt.Values.DefaultIfEmpty(0).Max();
        public string MostAngryAt => AngerAt.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault();

        public void Remember(string line, int max)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            Memory.Add(line);
            while (Memory.Count > max) Memory.RemoveAt(0);
        }
    }

    /// <summary>A short line for the event feed.</summary>
    public readonly struct SandboxEvent
    {
        public readonly float Time;
        public readonly string Text;
        public SandboxEvent(float time, string text) { Time = time; Text = text; }
    }

    /// <summary>Everything about one evening. Pure data; Runtime reads and moves things.</summary>
    public sealed class SandboxState
    {
        public readonly SandboxTuning Tuning;
        public readonly Dictionary<string, NpcMind> Minds = new();
        public readonly HashSet<string> FoundSecrets = new();
        public readonly HashSet<string> FoundClues = new();
        public readonly List<SandboxEvent> Events = new();
        public float CrateProgress;  // 0 at room 4, 1 at the pit
        public int CrateDamage;
        public bool CrateOpen;
        public bool CrateInPit;
        public bool Poured;
        public float Now;
        /// <summary>What is going on with the traveller right now, told to every NPC (e.g. the check-in).</summary>
        public string Situation = "";

        public SandboxState(SandboxTuning tuning = null)
        {
            Tuning = tuning ?? new SandboxTuning();
            foreach (var c in MotelCast.All) Minds[c.Id] = new NpcMind(c);
        }

        public NpcMind Mind(string id) => Minds.TryGetValue(id ?? "", out var m) ? m : null;
        public bool HasNumber(string id) => Mind(id)?.PlayerHasNumber == true;

        public void Log(string text)
        {
            Events.Add(new SandboxEvent(Now, text));
            if (Events.Count > 40) Events.RemoveAt(0);
        }
    }
}
