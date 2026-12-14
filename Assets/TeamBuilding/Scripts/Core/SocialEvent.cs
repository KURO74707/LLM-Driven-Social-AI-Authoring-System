using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    public enum SocialEventKind
    {
        Dialogue,
        WorkAlongside,
        LeadFromBack,
        Give,
        Shove,
        StepBetween,
        ShowEvidence,
        LogConcern,
        /// <summary>A phone message. Witnesses are the chat's members, not whoever is nearby.</summary>
        Text,
        /// <summary>Searching someone's belongings (Alex's snack stash, Priya's bag). TargetId = the owner.</summary>
        Search
    }

    /// <summary>
    /// Something the player or an NPC said or did. Physical acts are social events too: the Director scores
    /// them for every NPC who saw them, exactly like dialogue.
    /// </summary>
    public sealed class SocialEvent
    {
        public int Sequence { get; }
        public SocialEventKind Kind { get; }
        public string ActorId { get; }
        /// <summary>The NPC the event is aimed at or about (the one shoved, given food, shown evidence, addressed). May be null.</summary>
        public string TargetId { get; }
        public string ThreadId { get; }
        public bool? GuessCorrect { get; }
        /// <summary>Spoken words, or a short description of a physical act.</summary>
        public string Content { get; }
        public string EvidenceId { get; }
        /// <summary>The clue shown, when the event is ShowEvidence and the caller knows it. Its public description goes to the Director.</summary>
        public ClueInfo Clue { get; }
        /// <summary>NPCs who heard or saw it. The actor is never included.</summary>
        public IReadOnlyList<string> WitnessIds { get; }

        public SocialEvent(int sequence, SocialEventKind kind, string actorId, string targetId, string content,
            IEnumerable<string> witnessIds, string evidenceId = null, ClueInfo clue = null, string threadId = null,
            bool? guessCorrect = null)
        {
            if (clue != null) evidenceId = clue.Id;
            Clue = clue;
            if (string.IsNullOrWhiteSpace(actorId)) throw new ArgumentException("An event needs an actor.", nameof(actorId));
            Sequence = sequence;
            Kind = kind;
            ThreadId = threadId;
            GuessCorrect = guessCorrect;
            ActorId = actorId;
            TargetId = string.IsNullOrWhiteSpace(targetId) || targetId == actorId ? null : targetId;
            Content = content ?? string.Empty;
            EvidenceId = evidenceId;
            WitnessIds = (witnessIds ?? Enumerable.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id) && id != actorId).Distinct().ToList().AsReadOnly();
            if (kind == SocialEventKind.ShowEvidence && string.IsNullOrWhiteSpace(evidenceId))
                throw new ArgumentException("Showing evidence needs an evidence id.", nameof(evidenceId));
        }

        /// <summary>Pride applies when someone other than the listener and the actor saw it.</summary>
        public bool IsPublicFor(string listenerId) => WitnessIds.Any(id => id != listenerId);

        /// <summary>Words someone said or typed (as opposed to a physical act).</summary>
        public bool IsWords => Kind == SocialEventKind.Dialogue || Kind == SocialEventKind.Text;

        public string Describe()
        {
            switch (Kind)
            {
                case SocialEventKind.Dialogue: return Content;
                case SocialEventKind.WorkAlongside: return "[works alongside " + (TargetId ?? "the group") + " on the job]";
                case SocialEventKind.LeadFromBack: return "[stands back and gives orders while others do the work]";
                case SocialEventKind.Give: return "[gives " + (TargetId ?? "someone") + " " + (string.IsNullOrWhiteSpace(Content) ? "something" : Content) + "]";
                case SocialEventKind.Shove: return "[shoves " + (TargetId ?? "someone") + "]";
                case SocialEventKind.StepBetween: return "[steps between two people about to fight]" + (string.IsNullOrWhiteSpace(Content) ? "" : " " + Content);
                case SocialEventKind.ShowEvidence:
                    string shown = Clue == null ? EvidenceId : Clue.DisplayName + " (" + Clue.Description + ")";
                    return "[shows " + (TargetId ?? "the group") + " evidence: " + shown + "]" + (string.IsNullOrWhiteSpace(Content) ? "" : " " + Content);
                case SocialEventKind.Text: return "[text message] " + Content;
                case SocialEventKind.Search: return "[searches " + (TargetId == null ? "someone's" : TargetId + "'s") + " " + (string.IsNullOrWhiteSpace(Content) ? "belongings" : Content) + "]";
                case SocialEventKind.LogConcern: return "[logs an HR concern about " + (TargetId ?? "someone") + "]";
                default: return Content;
            }
        }
    }
}
