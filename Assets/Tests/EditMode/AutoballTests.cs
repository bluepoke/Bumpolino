using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>What counts as a Goal for whom in Autoball, when its clock stands still and how it ends.</summary>
    public class AutoballTests
    {
        const float StepTime = 1f / 60f;

        AutoballGame game;
        RaceClock clock;

        [SetUp]
        public void KickOff()
        {
            game = default;
            clock = new RaceClock { Phase = RacePhase.Underway };
        }

        [Test]
        public void It_begins_with_the_same_lights_as_a_Race()
        {
            clock = default;
            var race = default(RaceClock);
            for (var seconds = 0f; seconds < 10f; seconds += StepTime)
            {
                Step();
                race = RaceRules.StepClock(race, new RaceFacts { Vehicles = 2 }, StepTime);
                Assert.That(clock, Is.EqualTo(race));
            }
            Assert.That(game.SecondsPlayed, Is.EqualTo(4f).Within(0.1f), "only from the green light on");
        }

        [Test]
        public void The_Team_with_more_Goals_wins_after_three_minutes()
        {
            Score(Team.Dots);
            Play(179f - game.SecondsPlayed);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Underway));
            Assert.That(AutoballRules.SecondsLeft(game), Is.EqualTo(1f).Within(0.1f));
            Play(1.1f);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(game.Leading, Is.EqualTo(Team.Dots));
            Assert.That(AutoballRules.SecondsLeft(game), Is.Zero);
        }

        [Test]
        public void After_a_Goal_there_is_time_to_cheer_and_then_a_countdown_to_the_next_kick_off()
        {
            Play(10f);
            Step(goal: Team.Stripes);
            Assert.That((game.GoalsOf(Team.Stripes), game.GoalsOf(Team.Dots)), Is.EqualTo((1, 0)));
            Play(1.9f);
            Assert.That(game.Stage, Is.EqualTo(AutoballStage.Cheering));
            Play(0.2f);
            Assert.That(game.Stage, Is.EqualTo(AutoballStage.KickOff));
            Assert.That(AutoballRules.SecondsToKickOff(game), Is.EqualTo(2.9f).Within(0.1f));
            Play(2.8f);
            Assert.That(game.Stage, Is.EqualTo(AutoballStage.KickOff));
            Play(0.2f);
            Assert.That(game.Stage, Is.EqualTo(AutoballStage.Playing));
        }

        [Test]
        public void The_clock_stands_still_between_a_Goal_and_the_next_kick_off()
        {
            Play(10f);
            Step(goal: Team.Stripes);
            Play(4.9f);
            Assert.That(game.SecondsPlayed, Is.EqualTo(10f).Within(0.1f));
            Play(1.1f);
            Assert.That(game.SecondsPlayed, Is.EqualTo(11f).Within(0.1f));
        }

        [Test]
        public void The_Ball_does_not_count_again_before_the_next_kick_off()
        {
            Step(goal: Team.Stripes);
            for (var seconds = 0f; seconds < 4.9f; seconds += StepTime) Step(goal: Team.Stripes);
            Assert.That(game.GoalsOf(Team.Stripes), Is.EqualTo(1));
        }

        [Test]
        public void In_a_tie_the_next_Goal_wins_once_it_was_cheered()
        {
            Score(Team.Stripes);
            Score(Team.Dots);
            Play(200f - game.SecondsPlayed);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Underway));
            Assert.That(AutoballRules.IsExtraTime(game), Is.True);
            Assert.That(AutoballRules.SecondsLeft(game), Is.EqualTo(100f).Within(0.1f));

            Step(goal: Team.Dots);
            Play(1.9f);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Underway), "still cheering");
            Play(0.2f);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(game.Leading, Is.EqualTo(Team.Dots));
        }

        [Test]
        public void It_is_a_draw_if_there_is_no_Goal_in_two_more_minutes()
        {
            Play(299f);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Underway));
            Play(1.1f);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(game.Leading, Is.Null);
        }

        [Test]
        public void Whoever_enters_joins_the_smaller_Team()
        {
            Assert.That(Enumerable.Range(0, 5).Select(vehicle => ScoresOf(5)[vehicle].Team),
                Is.EqualTo(new[] { Team.Stripes, Team.Dots, Team.Stripes, Team.Dots, Team.Stripes }));
        }

        [Test]
        public void Whoever_has_chosen_a_Team_plays_for_it_and_the_next_ones_fill_up_the_other()
        {
            var scores = new AutoballScores();
            scores.Enter(Team.Dots);
            scores.Enter(Team.Dots);
            for (var i = 0; i < 4; i++) scores.Enter();
            Assert.That(Enumerable.Range(0, 6).Select(vehicle => scores[vehicle].Team), Is.EqualTo(new[] { Team.Dots, Team.Dots, Team.Stripes, Team.Stripes, Team.Stripes, Team.Dots }));
        }

        // Stripes are 0 and 2, Dots are 1 and 3.
        [Test]
        public void A_Goal_belongs_to_whoever_of_the_scoring_Team_touched_the_Ball_last()
        {
            var scores = ScoresOf(4);
            scores.CountTouch(0, 10f);
            scores.CountTouch(2, 11f);
            scores.CountTouch(1, 12f);
            scores.CountGoal(Team.Stripes, 15.9f);
            Assert.That(GoalsIn(scores), Is.EqualTo(new[] { 0, 0, 1, 0 }), "even if somebody else has touched it since");
            Assert.That(OwnGoalsIn(scores), Is.All.Zero);
        }

        [Test]
        public void It_is_an_own_Goal_if_the_scoring_Team_has_not_touched_the_Ball_for_five_seconds()
        {
            var scores = ScoresOf(4);
            scores.CountTouch(2, 10f);
            scores.CountTouch(3, 11f);
            scores.CountTouch(1, 12f);
            scores.CountGoal(Team.Stripes, 15.1f);
            Assert.That(GoalsIn(scores), Is.All.Zero);
            Assert.That(OwnGoalsIn(scores), Is.EqualTo(new[] { 0, 1, 0, 0 }));
        }

        [Test]
        public void A_shot_that_rolls_for_long_still_belongs_to_whoever_shot_it_if_nobody_else_touched_it()
        {
            var scores = ScoresOf(4);
            scores.CountTouch(1, 8f);
            scores.CountTouch(2, 10f);
            scores.CountGoal(Team.Stripes, 17f);
            Assert.That(GoalsIn(scores), Is.EqualTo(new[] { 0, 0, 1, 0 }));
        }

        [Test]
        public void Touches_from_before_the_last_kick_off_do_not_count()
        {
            var scores = ScoresOf(4);
            scores.CountTouch(0, 10f);
            scores.CountGoal(Team.Stripes, 11f);
            scores.CountTouch(1, 11.5f);
            scores.CountGoal(Team.Stripes, 12f);
            Assert.That(GoalsIn(scores), Is.EqualTo(new[] { 1, 0, 0, 0 }));
            Assert.That(OwnGoalsIn(scores), Is.EqualTo(new[] { 0, 1, 0, 0 }));
            scores.CountGoal(Team.Dots, 13f);
            Assert.That(GoalsIn(scores), Is.EqualTo(new[] { 1, 0, 0, 0 }), "of nobody");
        }

        [Test]
        public void The_winning_Team_comes_first_and_in_a_Team_whoever_scored_the_most()
        {
            var scores = ScoresOf(4);
            Shoot(3, Team.Dots);
            Shoot(3, Team.Dots);
            Shoot(0, Team.Dots);
            Shoot(2, Team.Stripes);
            Assert.That(scores.Order(new AutoballGame { GoalsOfStripes = 1, GoalsOfDots = 3 }), Is.EqualTo(new[] { 3, 1, 2, 0 }));

            void Shoot(int vehicle, Team team)
            {
                scores.CountTouch(vehicle, 1f);
                scores.CountGoal(team, 1f);
            }
        }

        static AutoballScores ScoresOf(int vehicles)
        {
            var scores = new AutoballScores();
            for (var i = 0; i < vehicles; i++) scores.Enter();
            return scores;
        }

        static int[] GoalsIn(AutoballScores scores) => Enumerable.Range(0, scores.Count).Select(i => scores[i].Goals).ToArray();

        static int[] OwnGoalsIn(AutoballScores scores) => Enumerable.Range(0, scores.Count).Select(i => scores[i].OwnGoals).ToArray();

        /// <summary>Up to the next kick-off.</summary>
        void Score(Team team)
        {
            Step(goal: team);
            Play(5.1f);
        }

        void Play(float seconds)
        {
            for (var played = 0f; played < seconds; played += StepTime) Step();
        }

        void Step(Team? goal = null)
        {
            game = AutoballRules.Step(game, clock, goal, StepTime);
            clock = AutoballRules.StepClock(clock, game, new RaceFacts { Vehicles = 2 }, StepTime);
        }
    }
}
