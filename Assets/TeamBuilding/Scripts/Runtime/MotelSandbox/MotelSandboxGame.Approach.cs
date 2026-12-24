using System.Collections.Generic;
using TeamBuilding.Social.Sandbox;
using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// NPCs who come up to the traveller on their own (Dec 23, Emily). One at a time, with a cooldown, never while
    /// the traveller is typing, on the phone or already talking to someone. The NPC walks over, says one line, and the
    /// traveller can answer (Enter) or walk away; walking away costs a little trust and annoys them.
    ///   Mae   - the traveller gets too close to the pit edge (sharper each time).
    ///   Rook  - the traveller inspects the crate's nails or label.
    ///   Juno  - the traveller talked with Rook where Juno couldn't hear; she wants to know what he said.
    /// </summary>
    public sealed partial class MotelSandboxGame
    {
        [Header("NPCs approaching you")]
        [Min(5f)] public float approachCooldown = 40f;
        [Tooltip("How close to the pit centre counts as the edge (the pit is 2 x 2 m).")]
        public float pitEdgeDistance = 1.9f;

        private sealed class Approaching
        {
            public MotelNpc Npc;
            public string Line;
            public float Started, ReachedAt = -1;
        }

        private Approaching approaching;
        private float nextApproachAt = 20f, pitWarnings, junoAskAt = -1, lastTalkedWithPlayer;
        private readonly Dictionary<string, float> lastSpokeToPlayer = new();
        private int pitWarnCount;
        private bool rookTalkUnheardByJuno;

        private static readonly string[] MaePit =
        {
            "Careful, that edge is soft. Step back.",
            "I said stay off the edge. It's not a viewing deck.",
            "Last time. Get off my site before you end up in there.",
        };
        private static readonly string[] RookCrate =
        {
            "Looking for something, friend?",
            "That's Mae's delivery. Nothing interesting in machine parts.",
            "You're very curious for someone just passing through.",
        };
        private static readonly string[] JunoAsk =
        {
            "So. What was Rook telling you?",
            "I saw you with Rook. Whatever he said, don't believe half of it. What did he say?",
            "Rook's been chatty tonight. What did he want with you?",
        };

        /// <summary>Called when the traveller says something to an NPC (aloud, whisper or text).</summary>
        private void NoteTalkedTo(string id, bool junoCouldHear)
        {
            lastSpokeToPlayer[id] = Time.time;
            lastTalkedWithPlayer = Time.time;
            if (id == MotelCast.Rook && !junoCouldHear)
            {
                rookTalkUnheardByJuno = true;
                if (junoAskAt < 0) junoAskAt = Time.time + Random.Range(20f, 45f);
            }
        }

        private bool PlayerBusy => typing || phoneOpen || Time.time - lastTalkedWithPlayer < 8f;

        private void UpdateApproaches()
        {
            if (approaching != null) { TickApproach(); return; }
            if (Time.time < nextApproachAt || PlayerBusy || State.CrateOpen || checkIn == CheckIn.Intro) return;

            // Mae: the traveller is at the pit edge.
            var mae = Npc(MotelCast.Mae);
            if (mae && crate && !mae.Busy && mae.Intent.Kind != IntentKind.Help)
            {
                var p = player.transform.position;
                var pit = crate.pit;
                if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(pit.x, 0, pit.z)) <= pitEdgeDistance
                    && Vector3.Distance(mae.transform.position, p) <= 20f)
                {
                    int i = Mathf.Min(pitWarnCount, MaePit.Length - 1);
                    pitWarnCount++;
                    if (pitWarnCount >= 2) Annoy(MotelCast.Mae, 6f * (pitWarnCount - 1));
                    StartApproach(mae, MaePit[i]);
                    return;
                }
            }

            // Juno: wants to know what Rook said.
            var juno = Npc(MotelCast.Juno);
            if (juno && rookTalkUnheardByJuno && junoAskAt > 0 && Time.time >= junoAskAt && !juno.Busy)
            {
                rookTalkUnheardByJuno = false;
                junoAskAt = -1;
                State.Mind(MotelCast.Juno).Remember("You saw the traveller talking with Rook and went to ask what he told them.", tuning.MemoryLines);
                StartApproach(juno, JunoAsk[Random.Range(0, JunoAsk.Length)]);
            }
        }

        /// <summary>Called when the traveller inspects a clue.</summary>
        private void OnInspected(string clueId)
        {
            if (clueId != "crate_nails" && clueId != "crate_label") return;
            var rook = Npc(MotelCast.Rook);
            if (!rook || approaching != null || rook.Busy || typing || phoneOpen) return;
            if (Vector3.Distance(rook.transform.position, player.transform.position) > 25f) return;
            State.Mind(MotelCast.Rook).Remember("The traveller was looking closely at the crate.", tuning.MemoryLines);
            Annoy(MotelCast.Rook, 5f);
            StartApproach(rook, RookCrate[Random.Range(0, RookCrate.Length)]);
        }

        private void StartApproach(MotelNpc npc, string line)
        {
            approaching = new Approaching { Npc = npc, Line = line, Started = Time.time };
            npc.Approach(player.transform);
        }

        private void TickApproach()
        {
            var a = approaching;
            if (!a.Npc) { EndApproach(); return; }
            if (a.ReachedAt < 0)
            {
                if (a.Npc.Near(player.transform.position, 1.9f))
                {
                    a.ReachedAt = Time.time;
                    a.Npc.ClearApproach();
                    SetTalkPartner(a.Npc);
                    Line(a.Npc, a.Line);
                    State.Mind(a.Npc.npcId).TalkedWithPlayer(MotelCast.NameOf(a.Npc.npcId), a.Line);
                }
                else if (Time.time - a.Started > 25f) EndApproach(); // couldn't reach you; give up quietly
                return;
            }
            // Reached: did the traveller answer, or walk off?
            if (lastSpokeToPlayer.TryGetValue(a.Npc.npcId, out var t) && t >= a.ReachedAt) { EndApproach(); return; }
            if (typing && talkPartner == a.Npc) return; // still typing an answer: not ignoring them
            if (typing && Vector3.Distance(a.Npc.transform.position, player.transform.position) <= tuning.TalkRadius) return;
            if (Vector3.Distance(a.Npc.transform.position, player.transform.position) > 6f || Time.time - a.ReachedAt > 14f)
            {
                var m = State.Mind(a.Npc.npcId);
                m.Trust = SandboxRules.Clamp100(m.Trust - 4);
                Annoy(a.Npc.npcId, 6f);
                m.Remember("The traveller ignored you and walked off.", tuning.MemoryLines);
                EndApproach();
            }
        }

        private void EndApproach()
        {
            if (approaching?.Npc) approaching.Npc.ClearApproach();
            approaching = null;
            nextApproachAt = Time.time + approachCooldown;
        }

        private void Annoy(string id, float amount)
        {
            var m = State.Mind(id);
            if (m != null) m.AngerAt[MotelCast.Player] = SandboxRules.Clamp100(m.Anger(MotelCast.Player) + amount);
        }
    }
}
