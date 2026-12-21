using System.Collections;
using TeamBuilding.Social.Sandbox;
using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// Why the traveller wanders around: they arrive last in line to check in. Rook is at the desk arguing about rent;
    /// when it's the traveller's turn, the room keys turn out to be on Otto's key ring and Juno goes looking for it.
    /// Bram secretly has the keys (secret "bram_keys"). Learning that and telling Juno checks you in; otherwise Juno
    /// gives up after a while and hands over a room anyway.
    /// </summary>
    public sealed partial class MotelSandboxGame
    {
        private enum CheckIn { Intro, Waiting, KeysKnown, Done }

        [Header("Check-in")]
        [Tooltip("Seconds Juno searches before she gives up and checks you in anyway.")]
        [Min(30f)] public float keySearchSeconds = 420f;

        private CheckIn checkIn = CheckIn.Intro;
        private float searchStarted;

        /// <summary>The current goal, shown at the top left and in the phone's Notes.</summary>
        public string Objective { get; private set; } = "Check in at the front desk.";

        private IEnumerator CheckInIntro()
        {
            State.Situation = "The traveller is waiting in line at the front desk to check in. Rook is at the desk ahead of them.";
            var juno = Npc(MotelCast.Juno);
            var rook = Npc(MotelCast.Rook);
            if (!juno) { checkIn = CheckIn.Done; yield break; }
            juno.HoldFor(rook ? rook.transform : player.transform, 999f);
            if (rook) rook.HoldFor(juno.transform, 999f);

            yield return new WaitForSeconds(2f);
            if (rook)
            {
                Line(juno, "Rook, rent was due Monday. Again.");
                yield return new WaitForSeconds(3.2f);
                Line(rook, "Otto and I have an understanding. Ask him.");
                yield return new WaitForSeconds(3.2f);
                Line(juno, "I would, if he'd pick up his phone.");
                yield return new WaitForSeconds(2.6f);
                Line(rook, "Then I guess it waits. Evening, stranger.");
                yield return new WaitForSeconds(1.5f);
                rook.Release();
            }

            juno.HoldFor(player.transform, 999f);
            yield return new WaitForSeconds(1.5f);
            Line(juno, "Next. One night? Cash or card, either's fine.");
            yield return new WaitForSeconds(3.5f);
            Line(juno, "Room keys are on Otto's ring, and Otto's not answering. Give me a few minutes.");
            yield return new WaitForSeconds(3f);

            checkIn = CheckIn.Waiting;
            searchStarted = Time.time;
            Objective = "Wait to check in. Juno is looking for Otto's key ring.";
            State.Situation = "The traveller is waiting to check in. The room keys are on Otto's key ring; Juno has gone looking for it. Otto isn't answering his phone.";
            State.Log("Juno went to look for Otto's keys");
            Toast("New goal: wait to check in. Look around while Juno finds the keys.", 6f, true);
            juno.Release();
        }

        /// <summary>Speak a scripted line and remember it so the model doesn't repeat it.</summary>
        private void Line(MotelNpc npc, string text)
        {
            Speak(npc, text, false);
            State.Mind(npc.npcId).Spoke(text);
        }

        private void UpdateCheckIn()
        {
            if (checkIn == CheckIn.Waiting && State.FoundSecrets.Contains("bram_keys"))
            {
                checkIn = CheckIn.KeysKnown;
                Objective = "Bram has Otto's keys. Tell Juno.";
                State.Situation = "The traveller is waiting to check in; Juno is searching for Otto's key ring. The traveller knows Bram has Otto's keys.";
                Toast("New goal: tell Juno that Bram has the keys.", 5f, true);
            }
            UpdateRoomGoal();
            if ((checkIn == CheckIn.Waiting || checkIn == CheckIn.KeysKnown) && Time.time - searchStarted >= keySearchSeconds)
            {
                var juno = Npc(MotelCast.Juno);
                if (juno) Line(juno, "Forget the keys. Room 3's unlocked, take it. I'll sort it out tomorrow.");
                FinishCheckIn();
            }
        }

        /// <summary>Called after an NPC answers the traveller (aloud, whisper or text).</summary>
        private void OnPlayerTalkedTo(string id)
        {
            if (checkIn != CheckIn.KeysKnown || id != MotelCast.Juno) return;
            var m = State.Mind(MotelCast.Juno);
            m.AngerAt[MotelCast.Bram] = SandboxRules.Clamp100(m.Anger(MotelCast.Bram) + 25);
            m.Trust = SandboxRules.Clamp100(m.Trust + 8);
            State.Log("Juno heard Bram has Otto's keys");
            FinishCheckIn();
            StartCoroutine(JunoKeysLine());
        }

        private IEnumerator JunoKeysLine()
        {
            yield return new WaitForSeconds(3f);
            var juno = Npc(MotelCast.Juno);
            if (juno) Line(juno, "Bram has Otto's keys? Of course he does. Room 3, door's open.");
        }

        private bool doorWasBlocked = true;

        private void UpdateRoomGoal()
        {
            if (checkIn != CheckIn.Done) return;
            bool blocked = DoorBlocked;
            if (blocked == doorWasBlocked) return;
            doorWasBlocked = blocked;
            Objective = blocked ? "Bram's crate is jammed against room 3. Get people to help push it." : "Your door is clear. Turn in, or stay and see this through.";
            if (!blocked) Toast("Room 3's door is clear.", 4f, true);
        }

        /// <summary>E on your own door.</summary>
        private void RoomDoor()
        {
            if (checkIn != CheckIn.Done) { ShowClue("Room 3", "Locked. You haven't checked in yet.", false); return; }
            if (DoorBlocked) { ShowClue("Room 3", "Bram's crate is jammed right against your door. One person won't shift it.", false); return; }
            ShowClue("Room 3", "Your room. Thin walls, one lamp. You could turn in... but the evening goes on outside.", false);
        }

        private void FinishCheckIn()
        {
            checkIn = CheckIn.Done;
            doorWasBlocked = DoorBlocked;
            Objective = doorWasBlocked ? "Checked in: room 3. Bram's crate is jammed against the door. Get people to help push it." : "Checked in: room 3. The evening is yours.";
            State.Situation = "The traveller has checked in to room 3 for the night.";
            Toast("Checked in: room 3", 5f, true);
        }
    }
}
