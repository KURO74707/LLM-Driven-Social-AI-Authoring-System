using System.Collections;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

/// <summary>Drives the authored Day 1 meetings on the grey box. The run owns their history.</summary>
internal sealed class DayOneTalks
{
    private readonly GameSession game;
    private readonly PrototypeRun run;
    private SocialTuning Tuning => game.director.Tuning;

    public DayOneTalks(GameSession game, PrototypeRun run)
    {
        this.game = game;
        this.run = run;
    }

    public void Begin()
    {
        var locations = game.player.spots.ToDictionary(s => s.Spot.Id, s => s.transform.position);
        locations["camp"] = GameObject.Find("Camp clearing").transform.position;
        foreach (var talk in IslandTalkContent.Conversations(1))
        {
            run.Overheard.Schedule(talk);
            run.StartCoroutine(Meet(talk, locations[talk.SpotId]));
        }
    }

    private IEnumerator Meet(NpcConversation talk, Vector3 centre)
    {
        var a = game.Body(talk.SpeakerIds[0]);
        var b = game.Body(talk.SpeakerIds[1]);
        while (talk.AfterMilestone != null && !run.Reached(talk.AfterMilestone)) yield return null;
        float due = talk.DelaySeconds + (talk.AfterMilestone == null ? 0 : game.Seconds);
        float deadline = due + game.Rules.TalkWaitSeconds;

        // Allow walking time so players arriving at 45 s can catch the spring conversation.
        float Travel(NpcBody body) => Vector3.Distance(body.transform.position, centre) / body.agent.speed;
        while (game.Seconds + Mathf.Max(Travel(a), Travel(b)) < due) yield return null;
        while (a.OnTrip || b.OnTrip || !a.agent.isOnNavMesh || !b.agent.isOnNavMesh)
        {
            if (game.Seconds >= deadline) yield break;
            yield return null;
        }

        var side = Vector3.right * (a.agent.radius + b.agent.radius);
        a.TravelTo(centre - side, b.transform);
        b.TravelTo(centre + side, a.transform);
        while (game.Seconds < deadline && (game.Seconds < due || !a.Arrived || !b.Arrived))
            yield return null;

        if (a.Arrived && b.Arrived)
        {
            for (int i = 0; i < talk.Lines.Count; i++)
            {
                if (!game.Running) yield break;
                bool first = talk.Lines[i].SpeakerId == a.Id;
                Speak(talk, i, first ? a : b, first ? b : a);
                yield return new WaitForSeconds(Tuning.ConversationLineSeconds);
            }
        }
        a.ResumeActivity();
        b.ResumeActivity();
    }

    private void Speak(NpcConversation talk, int index, NpcBody speaker, NpcBody listener)
    {
        var line = talk.Lines[index];
        var player = game.player.transform;
        var from = speaker.transform;
        float distance = PerceptionService.Distance(from, player);
        float angle = Vector3.Angle(from.forward, Vector3.ProjectOnPlane(player.position - from.position, Vector3.up));
        bool seen = Candor.SeesPlayer(angle, distance, game.senses.Clear(from, player), Tuning);
        bool covered = !Candor.SpeaksFreely(game.director.Graph, speaker.Id, seen, distance, Tuning);
        string words = covered ? line.CoverText : line.Text;
        var heard = words == null ? null : game.Chat.Heard(speaker, listener.Id, words);
        if (heard != null) speaker.Speak(heard.Text);
        var audible = heard?.Kind switch
        {
            ChatLineKind.Spoken => Audibility.Clear,
            ChatLineKind.Muffled => Audibility.Muffled,
            _ => Audibility.None
        };
        var reveal = run.Overheard.Record(talk, index, audible, covered, game.director.Graph);
        if (reveal != null) run.Ledger.RecordFact(speaker.Id, reveal);
    }
}
