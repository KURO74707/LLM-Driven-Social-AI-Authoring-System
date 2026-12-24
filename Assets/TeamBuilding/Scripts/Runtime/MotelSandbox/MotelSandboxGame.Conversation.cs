using TeamBuilding.Social.Sandbox;
using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// Keeps the NPC you're talking to in place (Dec 23, Emily): you can't walk while typing, so they shouldn't wander
    /// off mid-conversation. Opening the chat near someone makes them your partner. They stay while you type and while
    /// they think, then wait <see cref="talkHoldSeconds"/> after their reply. Start typing again inside that window
    /// and they keep waiting; let it run out and they go back to what they were doing.
    /// </summary>
    public sealed partial class MotelSandboxGame
    {
        [Header("Conversation")]
        [Tooltip("Seconds the NPC you're talking to waits for your next line after they reply.")]
        [Min(2f)] public float talkHoldSeconds = 10f;

        private MotelNpc talkPartner;
        private float partnerActiveAt;

        /// <summary>Called when the chat opens and when the traveller speaks to someone.</summary>
        private void SetTalkPartner(MotelNpc npc)
        {
            if (!npc) return;
            talkPartner = npc;
            partnerActiveAt = Time.time;
            npc.HoldFor(player.transform, talkHoldSeconds);
        }

        private void UpdateConversation()
        {
            if (!talkPartner) return;
            // Too far (pushed, or you walked away): the conversation is over.
            if (Vector3.Distance(talkPartner.transform.position, player.transform.position) > tuning.TalkRadius + 1f)
            {
                // Let them go now rather than when the last hold runs out (not during the scripted check-in).
                if (checkIn != CheckIn.Intro && !thinking.ContainsKey(talkPartner.npcId)) talkPartner.Release();
                talkPartner = null;
                return;
            }
            if (typing || thinking.ContainsKey(talkPartner.npcId)) partnerActiveAt = Time.time;
            float left = partnerActiveAt + talkHoldSeconds - Time.time;
            if (left <= 0f) { talkPartner = null; return; }
            talkPartner.HoldFor(player.transform, left);
        }
    }
}
