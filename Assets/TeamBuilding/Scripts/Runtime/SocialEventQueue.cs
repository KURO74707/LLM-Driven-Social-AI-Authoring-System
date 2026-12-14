using System.Linq;
using TeamBuilding.Social;
using UnityEngine;

public sealed class SocialEventQueue : MonoBehaviour
{
    public GameSession game;
    private readonly PendingEvents pending = new();
    public bool Full => pending.Full;
    public bool Idle => pending.Empty && !game.director.IsBusy;

    public bool PostText(SocialEvent message) => message.Kind == SocialEventKind.Text && pending.Enqueue(message);

    public bool Post(SocialEventKind kind, string actor, string target = null, string words = "",
        ClueInfo clue = null, Transform origin = null, bool? guessCorrect = null)
    {
        var source = origin ? origin : game.Actor(actor);
        var witnesses = game.senses.WitnessesOf(kind, source, actor);
        // A phone screen is only legible to nearby witnesses with sight.
        if (kind == SocialEventKind.ShowEvidence)
            witnesses = witnesses.Intersect(game.senses.WitnessesOf(SocialEventKind.Dialogue, source, actor)).ToArray();
        var e = new SocialEvent(game.director.NextSequence(), kind, actor, target, words, witnesses, clue: clue, guessCorrect: guessCorrect);
        if (pending.Enqueue(e)) return true;
        Debug.LogWarning($"[SOCIAL DIRECTOR] All pending slots contain lines. Dropped {kind}.");
        return false;
    }

    private void Update()
    {
        if (!game.director.IsBusy && pending.Take() is SocialEvent e) game.director.Submit(e);
    }
}
