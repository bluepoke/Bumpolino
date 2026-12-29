using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>How long a Derby lasts, what gives points in it and who wins.</summary>
    public class DerbyTests
    {
        const float StepTime = 1f / 60f;

        [Test]
        public void It_ends_three_minutes_after_the_green_light_without_a_last_chance()
        {
            var clock = new RaceClock { Phase = RacePhase.Underway };
            var seconds = 0f;
            for (; clock.Phase == RacePhase.Underway && seconds < 200f; seconds += StepTime) clock = Step(clock);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(seconds, Is.EqualTo(180f).Within(0.1f));
            Assert.That(Step(clock).Phase, Is.EqualTo(RacePhase.Over));
        }

        [Test]
        public void It_begins_with_the_same_lights_as_a_Race()
        {
            var derby = default(RaceClock);
            var race = default(RaceClock);
            for (var seconds = 0f; seconds < 10f; seconds += StepTime)
            {
                derby = Step(derby);
                race = RaceRules.StepClock(race, new RaceFacts { Vehicles = 2 }, StepTime);
                Assert.That(derby, Is.EqualTo(race));
            }
            Assert.That(derby.Phase, Is.EqualTo(RacePhase.Underway));
        }

        [Test]
        public void The_time_left_counts_down_from_the_green_light()
        {
            Assert.That(DerbyRules.SecondsLeft(new RaceClock { Phase = RacePhase.Lights, SecondsInPhase = 2f }), Is.EqualTo(180f));
            Assert.That(DerbyRules.SecondsLeft(new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = 50f }), Is.EqualTo(130f));
            Assert.That(DerbyRules.SecondsLeft(new RaceClock { Phase = RacePhase.Over, SecondsInPhase = 5f }), Is.Zero);
        }

        [Test]
        public void A_Bump_gives_one_point_and_a_Crash_three_to_whoever_has_caused_it()
        {
            var scores = ScoresOf(3);
            scores.CountBump(cause: 0, hit: 1, seconds: 5f);
            Assert.That(PointsIn(scores), Is.EqualTo(new[] { 1, 0, 0 }));
            scores.CountCrash(cause: 2, hit: 0, seconds: 8f);
            Assert.That(PointsIn(scores), Is.EqualTo(new[] { 1, 0, 3 }), "being hit costs nothing");
            Assert.That(scores[2].CrashesCaused, Is.EqualTo(1));
        }

        [Test]
        public void A_Bump_that_turns_into_a_Crash_does_not_count_as_a_Bump_too()
        {
            var scores = ScoresOf(3);
            scores.CountBump(0, 1, 5f);
            scores.CountCrash(0, 1, 5f);
            Assert.That(scores[0].Points, Is.EqualTo(3), "in the same moment");

            scores.CountBump(0, 2, 20f);
            scores.CountCrash(0, 2, 20.1f);
            Assert.That(scores[0].Points, Is.EqualTo(6), "in the next moment");
        }

        [Test]
        public void A_Bump_still_counts_if_the_Crash_is_another_one()
        {
            var scores = ScoresOf(3);
            scores.CountBump(0, 1, 5f);
            scores.CountCrash(2, 1, 5f);
            Assert.That(PointsIn(scores), Is.EqualTo(new[] { 1, 0, 3 }), "caused by somebody else");

            scores.CountCrash(0, 2, 5f);
            Assert.That(scores[0].Points, Is.EqualTo(4), "of somebody else");

            scores.CountCrash(0, 1, 10f);
            Assert.That(scores[0].Points, Is.EqualTo(7), "later");
        }

        [Test]
        public void Only_one_Crash_follows_from_a_Bump()
        {
            var scores = ScoresOf(2);
            scores.CountBump(0, 1, 5f);
            scores.CountCrash(0, 1, 5f);
            scores.CountCrash(0, 1, 5.5f);
            Assert.That(scores[0].Points, Is.EqualTo(6));
        }

        [Test]
        public void The_most_points_win()
        {
            var scores = ScoresOf(3);
            scores.CountBump(1, 0, 1f);
            for (var i = 0; i < 4; i++) scores.CountBump(2, 0, 10f * i);
            scores.CountCrash(0, 1, 60f);
            Assert.That(scores.Order(), Is.EqualTo(new[] { 2, 0, 1 }));
        }

        [Test]
        public void A_tie_goes_to_whoever_has_caused_more_Crashes()
        {
            var scores = ScoresOf(2);
            for (var i = 0; i < 3; i++) scores.CountBump(0, 1, 10f * i);
            scores.CountCrash(1, 0, 100f);
            Assert.That(PointsIn(scores), Is.EqualTo(new[] { 3, 3 }));
            Assert.That(scores.Order(), Is.EqualTo(new[] { 1, 0 }));
        }

        [Test]
        public void Then_it_goes_to_whoever_has_reached_their_points_first()
        {
            var scores = ScoresOf(3);
            scores.CountBump(1, 0, 10f);
            scores.CountBump(2, 0, 20f);
            scores.CountBump(2, 0, 30f);
            scores.CountBump(1, 0, 40f);
            Assert.That(scores.Order(), Is.EqualTo(new[] { 2, 1, 0 }));
        }

        [Test]
        public void Before_the_first_point_they_are_in_the_order_of_entering() =>
            Assert.That(ScoresOf(4).Order(), Is.EqualTo(new[] { 0, 1, 2, 3 }));

        static RaceClock Step(RaceClock clock) => DerbyRules.StepClock(clock, new RaceFacts { Vehicles = 2 }, StepTime);

        static DerbyScores ScoresOf(int vehicles)
        {
            var scores = new DerbyScores();
            for (var i = 0; i < vehicles; i++) scores.Enter();
            return scores;
        }

        static int[] PointsIn(DerbyScores scores)
        {
            var points = new int[scores.Count];
            for (var i = 0; i < points.Length; i++) points[i] = scores[i].Points;
            return points;
        }
    }
}
