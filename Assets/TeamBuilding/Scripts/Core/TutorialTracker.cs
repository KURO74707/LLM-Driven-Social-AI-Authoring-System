using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>Things the player can do that a tutorial step may wait for.</summary>
    public enum PlayerAction
    {
        Moved,
        LookedAround,
        OpenedApp,
        Talked,
        Pushed,
        NoticedSlacker,
        ReadDm,
        RepliedDm,
        PostedInGroup,
        GuessedIcebreaker,
        ShowedEvidence,
        Slept
    }

    public sealed class TutorialStep
    {
        public string Id { get; }
        public PlayerAction Waits { get; }
        /// <summary>How many times the action must happen (e.g. talk to 2 people).</summary>
        public int Count { get; }
        /// <summary>Short on-screen hint while the step is active.</summary>
        public string Hint { get; }

        public TutorialStep(string id, PlayerAction waits, string hint, int count = 1)
        {
            Id = id;
            Waits = waits;
            Hint = hint ?? string.Empty;
            Count = Math.Max(1, count);
        }
    }

    /// <summary>
    /// Ordered tutorial steps. The game reports what the player does; the tracker advances when the current
    /// step's action has happened enough times. Actions done early don't skip ahead, so hints stay in order.
    /// </summary>
    public sealed class TutorialTracker
    {
        private readonly List<TutorialStep> steps;
        private int progress;

        public int Index { get; private set; }
        public TutorialStep Current => Index < steps.Count ? steps[Index] : null;
        public bool IsComplete => Index >= steps.Count;
        public string Hint => Current?.Hint ?? string.Empty;
        public int Remaining(PlayerAction action) => steps.Skip(Index)
            .Where(s => s.Waits == action).Sum(s => s.Count) - (Current?.Waits == action ? progress : 0);
        public event Action<TutorialStep> Completed;

        public TutorialTracker(IEnumerable<TutorialStep> steps) => this.steps = (steps ?? Enumerable.Empty<TutorialStep>()).ToList();

        /// <summary>Reports an action. Returns true if it completed the current step.</summary>
        public bool Report(PlayerAction action)
        {
            var step = Current;
            if (step == null || step.Waits != action) return false;
            if (++progress < step.Count) return false;
            progress = 0;
            Index++;
            Completed?.Invoke(step);
            return true;
        }

        /// <summary>Skips the current step (for players who already know how to play).</summary>
        public void Skip()
        {
            if (IsComplete) return;
            var step = Current;
            progress = 0;
            Index++;
            Completed?.Invoke(step);
        }
    }
}
