using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>
    /// A physical job that needs several bodies (hauling the crate, carrying logs, pushing the boat).
    /// Pure bookkeeping: Runtime reports who is pushing each frame; this decides progress and whether the
    /// player led from the front or the back.
    /// </summary>
    public sealed class JobState
    {
        private readonly HashSet<string> everContributed = new HashSet<string>(StringComparer.Ordinal);
        private float intervalSeconds;
        private float intervalPlayerSeconds;

        public string Id { get; }
        public int RequiredBodies { get; }
        /// <summary>Progress per second at exactly the required effort. More effort goes proportionally faster.</summary>
        public float BaseRatePerSecond { get; }
        public float Progress { get; private set; }
        public bool IsComplete => Progress >= 1f;
        public float ElapsedSeconds { get; private set; }
        public float PlayerPushSeconds { get; private set; }
        public IReadOnlyCollection<string> EverContributed => everContributed;

        public JobState(string id, int requiredBodies, float secondsAtRequiredEffort)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A job needs an id.", nameof(id));
            Id = id;
            RequiredBodies = Math.Max(1, requiredBodies);
            BaseRatePerSecond = secondsAtRequiredEffort > 0 ? 1f / secondsAtRequiredEffort : 1f;
        }

        public float PlayerShare => ElapsedSeconds <= 0 ? 0 : PlayerPushSeconds / ElapsedSeconds;

        /// <summary>Total effort from the contributors: 1 per full worker, less for reluctant ones.</summary>
        public static float Effort(IEnumerable<KeyValuePair<string, float>> contributors) =>
            (contributors ?? Enumerable.Empty<KeyValuePair<string, float>>()).Sum(c => Math.Max(0f, Math.Min(1f, c.Value)));

        /// <summary>
        /// Advances the job. <paramref name="contributors"/> maps each actor pushing right now (player included)
        /// to their effort, 0-1. Nothing moves until the effort reaches the required number of bodies.
        /// </summary>
        public void Tick(float deltaSeconds, IReadOnlyDictionary<string, float> contributors, string playerId)
        {
            if (deltaSeconds <= 0 || IsComplete) return;
            contributors = contributors ?? new Dictionary<string, float>();
            ElapsedSeconds += deltaSeconds;
            intervalSeconds += deltaSeconds;
            bool playerPushing = playerId != null && contributors.TryGetValue(playerId, out float playerEffort) && playerEffort > 0;
            if (playerPushing)
            {
                PlayerPushSeconds += deltaSeconds;
                intervalPlayerSeconds += deltaSeconds;
            }
            foreach (var pair in contributors) if (pair.Value > 0) everContributed.Add(pair.Key);

            float effort = Effort(contributors);
            if (effort + 1e-4f < RequiredBodies) return;
            Progress = Math.Min(1f, Progress + BaseRatePerSecond * (effort / RequiredBodies) * deltaSeconds);
        }

        /// <summary>
        /// Every report interval, turns the player's share of the work into a social event kind:
        /// WorkAlongside if they pushed enough of the interval, LeadFromBack otherwise. Null until an interval ends.
        /// </summary>
        public SocialEventKind? TakeLeadershipReport(SocialTuning tuning, bool force = false)
        {
            tuning = tuning ?? new SocialTuning();
            if (intervalSeconds <= 0 || (!force && intervalSeconds < tuning.JobReportIntervalSeconds)) return null;
            float share = intervalPlayerSeconds / intervalSeconds;
            intervalSeconds = 0;
            intervalPlayerSeconds = 0;
            return share >= tuning.WorkAlongsideMinShare ? SocialEventKind.WorkAlongside : SocialEventKind.LeadFromBack;
        }
    }
}
