using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social.Sandbox;
using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// Helpers don't stay for free (Dec 23, Emily): after a while of pushing they stop. Bram catches his breath and
    /// goes back; anyone else wanders off and has to be talked back in. Annoyed helpers walk off (SandboxRules.Decide).
    /// </summary>
    public sealed partial class MotelSandboxGame
    {
        private static readonly string[] TiredLines =
        {
            "That's it, my back's done. Find someone else.",
            "I need a smoke. Don't wait for me.",
            "Hang on, I left something on. Back in a bit. Maybe.",
            "This isn't my crate. I've done my share.",
        };
        private static readonly string[] BramRestLines =
        {
            "*puffs* Give me a second.",
            "Hold on... my arms are jelly.",
            "*leans on the crate, breathing hard*",
        };
        private static readonly string[] LotLines =
        {
            "It's rocking, but it won't roll on the gravel. We need one more.",
            "Two of us won't get it across the lot. Get someone else.",
        };
        // Each helper keeps the same push spot while they help, so a helper coming back from a break doesn't swap
        // spots with someone already pushing and leave both standing in each other's way (Codex playtest, 079cc0d).
        // Slot 1 (the middle) is the traveller's, so NPCs take the sides first.
        private static readonly int[] SlotOrder = { 0, 2, 1 };
        private readonly Dictionary<string, int> pushSlot = new();

        private void AssignPushSlots()
        {
            foreach (var n in npcs)
                if (n && n.Intent.Kind != IntentKind.Help) pushSlot.Remove(n.npcId);
            foreach (var n in npcs)
            {
                if (!n || n.Intent.Kind != IntentKind.Help || pushSlot.ContainsKey(n.npcId)) continue;
                int free = SlotOrder.FirstOrDefault(x => !pushSlot.ContainsValue(x));
                pushSlot[n.npcId] = pushSlot.Count < SlotOrder.Length ? free : 0;
            }
        }

        private float nextLotLineAt;
        private bool doorWasClear;

        private void TireHelpers()
        {
            float dt = Time.deltaTime;
            foreach (var n in npcs)
            {
                if (!n) continue;
                bool pushing = n.Intent.Kind == IntentKind.Help && n.AtCrate && !n.Busy;
                if (!SandboxRules.TickHelper(State, n.npcId, pushing, dt)) continue;
                bool bram = n.npcId == MotelCast.Bram;
                var line = bram ? BramRestLines[Random.Range(0, BramRestLines.Length)] : TiredLines[Random.Range(0, TiredLines.Length)];
                Line(n, line);
                State.Log($"{MotelCast.NameOf(n.npcId)} {(bram ? "stopped to rest" : "got tired and stopped helping")}");
                nextIntentTick = 0; // pick new intents now so they step away
            }

            // Once the door is clear, two pushers only rock it: Bram says they need a third.
            bool doorClear = crate.Moved >= tuning.DoorClearDistance;
            if (doorClear && !doorWasClear) { nextLotLineAt = Time.time + 6f; State.Log("Room 3's door is clear"); }
            doorWasClear = doorClear;
            if (tuning.LotNeedsThree && doorClear && Pushers == 2 && Time.time >= nextLotLineAt)
            {
                var bram = Npc(MotelCast.Bram);
                if (bram && bram.AtCrate && !bram.Busy) Line(bram, LotLines[Random.Range(0, LotLines.Length)]);
                nextLotLineAt = Time.time + 30f;
            }
        }
    }
}
