using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Counts the points of all Vehicles in a Derby. They are numbered from 0 in the order of entering.</summary>
    public sealed class DerbyScores
    {
        const int PointsForBump = 1;
        const int PointsForCrash = 3;

        readonly List<DerbyScore> scores = new List<DerbyScore>();

        // By who has caused it and who was hit.
        readonly Dictionary<(int cause, int hit), float> lastBumps = new Dictionary<(int, int), float>();

        /// <summary>How many Vehicles there are.</summary>
        public int Count => scores.Count;

        /// <summary>Only set to take over what somebody else has counted.</summary>
        public DerbyScore this[int vehicle]
        {
            get => scores[vehicle];
            set => scores[vehicle] = value;
        }

        /// <summary>One more Vehicle takes part.</summary>
        public void Enter() => scores.Add(default);

        /// <param name="seconds">Since the green light.</param>
        public void CountBump(int cause, int hit, float seconds)
        {
            Add(cause, PointsForBump, 0, seconds);
            lastBumps[(cause, hit)] = seconds;
        }

        /// <summary>One that a Bump has just turned into counts instead of that Bump.</summary>
        /// <param name="seconds">Since the green light.</param>
        public void CountCrash(int cause, int hit, float seconds)
        {
            var wasBump = lastBumps.TryGetValue((cause, hit), out var bumpedAt) && seconds - bumpedAt < BumpRules.SecondsPerBump;
            lastBumps.Remove((cause, hit));
            Add(cause, wasBump ? PointsForCrash - PointsForBump : PointsForCrash, 1, seconds);
        }

        /// <summary>Who is first, second and so on.</summary>
        public IReadOnlyList<int> Order() => Enumerable.Range(0, scores.Count)
            .OrderByDescending(i => scores[i].Points)
            .ThenByDescending(i => scores[i].CrashesCaused)
            .ThenBy(i => scores[i].ReachedAt)
            .ToArray();

        void Add(int vehicle, int points, int crashes, float seconds)
        {
            var score = scores[vehicle];
            score.Points += points;
            score.CrashesCaused += crashes;
            score.ReachedAt = seconds;
            scores[vehicle] = score;
        }
    }
}
