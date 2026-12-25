using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Who is ahead of whom.</summary>
    public class PositionTests : RaceRuleTests
    {
        [Test]
        public void Whoever_has_passed_more_Checkpoints_is_ahead_also_of_a_lapped_Vehicle()
        {
            AssertOrder(
                (After(passed: 20), 1f),
                // A lap behind, but further round the Track.
                (After(passed: 17), 50f),
                (After(passed: 14), 1f));
        }

        [Test]
        public void Between_the_same_Checkpoints_the_metres_decide()
        {
            AssertOrder((After(passed: 7), 12.5f), (After(passed: 7), 12f), (After(passed: 7), 0f));
        }

        [Test]
        public void Whoever_goes_back_falls_behind()
        {
            var turnedAround = After(passed: 7);
            turnedAround.CheckpointsGoneBack = 2;
            AssertOrder((After(passed: 6), 3f), (turnedAround, 10f), (After(passed: 5), 2f));
        }

        [Test]
        public void A_shortcut_does_not_move_a_Vehicle_ahead()
        {
            var cutting = After(passed: 7);
            cutting.HasMissedCheckpoint = true;
            AssertOrder((After(passed: 7), 2f), (cutting, 15f), (After(passed: 6), 15f));
        }

        [Test]
        public void Finished_Vehicles_stay_in_the_order_in_which_they_came_in()
        {
            var winner = Finish(before: 0);
            var second = Finish(before: 1);
            AssertOrder((winner, 0f), (second, 15f), (After(passed: 18), 15f));
        }

        [Test]
        public void Nothing_changes_once_the_Race_is_over()
        {
            DriveLaps(3);
            var over = new RaceClock { Phase = RacePhase.Over };
            Assert.That(RaceRules.Step(ThreeLaps, over, progress, Facts(0), Second), Is.EqualTo((progress, RaceEvents.None)));
        }

        RaceProgress After(int passed) => new RaceProgress { CheckpointsPassed = passed };

        RaceProgress Finish(int before)
        {
            progress = default;
            DriveLaps(3);
            Step(new StepFacts { PassedCheckpoint = 0, AlreadyFinished = before });
            Assert.That(progress.FinishPosition, Is.EqualTo(before + 1));
            return progress;
        }

        /// <param name="expected">From the first to the last.</param>
        static void AssertOrder(params (RaceProgress progress, float metres)[] expected)
        {
            Assert.That(RaceRules.Order(expected), Is.EqualTo(Enumerable.Range(0, expected.Length)));
            Assert.That(RaceRules.Order(expected.Reverse().ToArray()), Is.EqualTo(Enumerable.Range(0, expected.Length).Reverse()));
        }
    }
}
