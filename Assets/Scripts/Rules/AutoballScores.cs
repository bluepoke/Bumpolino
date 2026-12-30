using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Knows the Teams in Autoball and whose Goals count for whom. The Vehicles are numbered from 0 in the order of entering.</summary>
    public sealed class AutoballScores
    {
        /// <summary>From the last touch by the scoring Team to a Goal that still belongs to it, although others have touched the Ball since.</summary>
        const float LongestToGoal = 5f;

        readonly List<AutoballScore> scores = new List<AutoballScore>();

        // The last one of each Team. The last of all is at the end.
        readonly List<(int vehicle, float seconds)> touches = new List<(int, float)>();

        /// <summary>How many Vehicles there are.</summary>
        public int Count => scores.Count;

        /// <summary>Only set to take over what somebody else has counted.</summary>
        public AutoballScore this[int vehicle]
        {
            get => scores[vehicle];
            set => scores[vehicle] = value;
        }

        /// <summary>One more Vehicle takes part.</summary>
        /// <param name="team">The one that its Player has chosen. The smaller one without a choice.</param>
        public void Enter(Team? team = null) => scores.Add(new AutoballScore { Team = team ?? NextTeam });

        /// <summary>That of the next one who enters without a choice.</summary>
        public Team NextTeam => TeamRules.Smaller(scores.Select(score => score.Team));

        /// <summary>A Vehicle and the Ball have hit each other.</summary>
        /// <param name="seconds">Played so far.</param>
        public void CountTouch(int vehicle, float seconds)
        {
            touches.RemoveAll(touch => scores[touch.vehicle].Team == scores[vehicle].Team);
            touches.Add((vehicle, seconds));
        }

        /// <summary>
        /// Gives a Goal to whoever of the scoring Team touched the Ball last, or else as an own Goal to whoever touched it
        /// last. All touches are forgotten then.
        /// </summary>
        /// <param name="team">The one that has scored.</param>
        /// <param name="seconds">Played so far.</param>
        public void CountGoal(Team team, float seconds)
        {
            if (touches.Count > 0)
            {
                var (last, _) = touches[touches.Count - 1];
                var scorers = touches.Where(touch => scores[touch.vehicle].Team == team && (touch.vehicle == last || seconds - touch.seconds <= LongestToGoal)).ToArray();
                if (scorers.Length > 0) Add(scorers[0].vehicle, goals: 1, ownGoals: 0);
                else Add(last, goals: 0, ownGoals: 1);
            }
            touches.Clear();
        }

        /// <summary>Who is first, second and so on. The Team with more Goals comes first.</summary>
        /// <param name="game">Has the Goals of the Teams.</param>
        public IReadOnlyList<int> Order(AutoballGame game) => Enumerable.Range(0, scores.Count)
            .OrderByDescending(i => game.GoalsOf(scores[i].Team))
            .ThenBy(i => scores[i].Team)
            .ThenByDescending(i => scores[i].Goals)
            .ThenBy(i => scores[i].OwnGoals)
            .ToArray();

        void Add(int vehicle, int goals, int ownGoals)
        {
            var score = scores[vehicle];
            score.Goals += goals;
            score.OwnGoals += ownGoals;
            scores[vehicle] = score;
        }
    }
}
