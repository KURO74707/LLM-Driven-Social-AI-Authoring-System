using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>Where a scripted line appears.</summary>
    public enum BeatChannel { Say, GroupChat, DirectMessage, Notification, Stage }

    /// <summary>
    /// A scripted story moment (Greg's welcome, Sam's DM about the tent, Greg's "big news tomorrow" text).
    /// Beats keep the plot on rails; the LLM only fills free conversation around them.
    /// </summary>
    public sealed class StoryBeat
    {
        public string Id { get; }
        /// <summary>The beat fires once this tutorial step is done (null = no step needed).</summary>
        public string AfterStep { get; }
        /// <summary>...and at least this many seconds after the step completed (or after the day started).</summary>
        public float DelaySeconds { get; }
        public string SpeakerId { get; }
        public BeatChannel Channel { get; }
        public string Text { get; }
        /// <summary>For Stage beats: an action the Unity side runs (e.g. "move_to_dinner", "alex_greg_argue").</summary>
        public string StageCue { get; }

        public StoryBeat(string id, string afterStep, float delaySeconds, string speakerId, BeatChannel channel, string text, string stageCue = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A beat needs an id.", nameof(id));
            Id = id;
            AfterStep = string.IsNullOrWhiteSpace(afterStep) ? null : afterStep;
            DelaySeconds = Math.Max(0, delaySeconds);
            SpeakerId = speakerId;
            Channel = channel;
            Text = text ?? string.Empty;
            StageCue = stageCue;
        }
    }

    /// <summary>Fires each beat once, in authored order, when its step is done and its delay has passed.</summary>
    public sealed class BeatScheduler
    {
        private readonly List<StoryBeat> beats;
        private readonly HashSet<string> fired = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> stepDoneAt = new Dictionary<string, float>(StringComparer.Ordinal);

        public BeatScheduler(IEnumerable<StoryBeat> beats)
        {
            this.beats = (beats ?? Enumerable.Empty<StoryBeat>()).ToList();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var beat in this.beats)
                if (!ids.Add(beat.Id)) throw new ArgumentException($"Duplicate beat '{beat.Id}'.");
        }

        public bool HasFired(string beatId) => fired.Contains(beatId);

        public void StepCompleted(string stepId, float atSeconds)
        {
            if (!string.IsNullOrEmpty(stepId) && !stepDoneAt.ContainsKey(stepId)) stepDoneAt[stepId] = atSeconds;
        }

        /// <summary>Beats due at <paramref name="nowSeconds"/>, each returned once.</summary>
        public IReadOnlyList<StoryBeat> Due(float nowSeconds)
        {
            var due = new List<StoryBeat>();
            foreach (var beat in beats)
            {
                if (fired.Contains(beat.Id)) continue;
                float from = 0;
                if (beat.AfterStep != null && !stepDoneAt.TryGetValue(beat.AfterStep, out from)) continue;
                if (nowSeconds - from < beat.DelaySeconds) continue;
                fired.Add(beat.Id);
                due.Add(beat);
            }
            return due;
        }
    }
}
