using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>How far two Vehicles have got after they have swapped places, on a Track with six Checkpoints.</summary>
    public class SwapRuleTests
    {
        static readonly RaceConfiguration ThreeLaps = new RaceConfiguration(3, 6);
        static readonly RaceClock Underway = new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = 60f };

        [Test]
        public void Both_go_on_from_where_the_other_one_was_also_in_different_laps()
        {
            var behind = After(default, 0, 1, 2);
            var ahead = After(default, 0, 1, 2, 3, 4, 5, 0, 1, 2, 3);
            var (user, other) = RaceRules.SwapPlaces(behind, ahead);
            Assert.That((user.LapOf(ThreeLaps), other.LapOf(ThreeLaps)), Is.EqualTo((2, 1)));

            user = After(user, 4, 5, 0);
            other = After(other, 3, 4, 5, 0);
            Assert.That((user.HasMissedCheckpoint, other.HasMissedCheckpoint), Is.EqualTo((false, false)));
            Assert.That((user.LapOf(ThreeLaps), other.LapOf(ThreeLaps)), Is.EqualTo((3, 2)));
        }

        [Test]
        public void Whoever_gets_to_where_a_Checkpoint_was_missed_has_to_go_back_and_the_other_one_does_not()
        {
            var lost = After(default, 0, 1, 4);
            Assert.That(lost.HasMissedCheckpoint, Is.True);
            var ahead = After(default, 0, 1, 2, 3);
            var (user, other) = RaceRules.SwapPlaces(lost, ahead);
            Assert.That((user.HasMissedCheckpoint, other.HasMissedCheckpoint), Is.EqualTo((false, true)));
            Assert.That(After(user, 4, 5, 0).LapOf(ThreeLaps), Is.EqualTo(2));
            Assert.That(After(other, 5, 0).LapOf(ThreeLaps), Is.EqualTo(1), "a shortcut still does not count");
            Assert.That(After(other, 3, 4, 5, 0).LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void Whoever_gets_to_where_the_other_one_has_turned_around_goes_on_from_there()
        {
            var turned = After(default, 0, 1, 2, 3);
            turned.CheckpointsGoneBack = 2;
            var (user, other) = RaceRules.SwapPlaces(After(default, 0, 1), turned);
            Assert.That((user.CheckpointsGoneBack, other.CheckpointsGoneBack), Is.EqualTo((2, 0)));
            Assert.That(user.LastCheckpoint(ThreeLaps), Is.EqualTo(1));
        }

        [Test]
        public void Fuel_and_the_Start_Boost_stay_with_their_Vehicle_and_nobody_is_stuck_any_more()
        {
            var one = new RaceProgress { CheckpointsPassed = 2, FuelUsed = 0.9f, HasTriedStartBoost = true, SecondsLeftOfStartBoost = 0.5f, SecondsHelpless = 1.9f };
            var two = new RaceProgress { CheckpointsPassed = 3, FuelUsed = 0.1f, SecondsHelpless = 1f };
            var (user, other) = RaceRules.SwapPlaces(one, two);
            Assert.That(user, Is.EqualTo(new RaceProgress { CheckpointsPassed = 3, FuelUsed = 0.9f, HasTriedStartBoost = true, SecondsLeftOfStartBoost = 0.5f }));
            Assert.That(other, Is.EqualTo(new RaceProgress { CheckpointsPassed = 2, FuelUsed = 0.1f }));
        }

        static RaceProgress After(RaceProgress progress, params int[] checkpoints)
        {
            foreach (var checkpoint in checkpoints) (progress, _) = RaceRules.Step(ThreeLaps, Underway, progress, new StepFacts { PassedCheckpoint = checkpoint }, 0.1f);
            return progress;
        }
    }
}
