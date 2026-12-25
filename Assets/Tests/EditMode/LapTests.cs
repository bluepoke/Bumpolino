using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Counts laps and notices shortcuts.</summary>
    public class LapTests : RaceRuleTests
    {
        [Test]
        public void The_first_lap_begins_before_the_start_line()
        {
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(1));
            Pass(0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(1));
        }

        [Test]
        public void Passing_every_Checkpoint_and_the_line_starts_the_next_lap()
        {
            Pass(0, 1, 2, 3, 4, 5);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(1));

            Pass(0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
            Assert.That(events, Is.EqualTo(RaceEvents.LapStarted));
        }

        [Test]
        public void The_Race_is_over_after_the_last_lap()
        {
            DriveLaps(3);
            Assert.That(progress.HasFinished, Is.False, "not before the line");

            Pass(0);
            Assert.That(progress.HasFinished, Is.True);
            Assert.That(events, Is.EqualTo(RaceEvents.Finished));
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(3), "there is no fourth lap");
        }

        [Test]
        public void Nothing_counts_after_the_finish()
        {
            DriveLaps(3);
            Pass(0);
            var finished = progress;

            DriveLaps(1);
            PassBackwards(0);
            Pass(3);
            Assert.That(progress, Is.EqualTo(finished));
            Assert.That(events, Is.EqualTo(RaceEvents.None));
        }

        [Test]
        public void A_shortcut_does_not_count_as_a_lap()
        {
            Pass(0, 1, 4, 5, 0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(1));
        }

        [Test]
        public void A_single_missed_Checkpoint_is_forgiven([Values(1, 2, 3, 4, 5)] int missed)
        {
            foreach (var checkpoint in new[] { 0, 1, 2, 3, 4, 5, 0 })
            {
                if (checkpoint == missed) continue;
                Pass(checkpoint);
                Assert.That(progress.HasMissedCheckpoint, Is.False);
            }
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void Even_every_other_Checkpoint_is_enough()
        {
            for (var lap = 0; lap < 3; lap++) Pass(0, 2, 4);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(3));
            Assert.That(progress.HasFinished, Is.False);

            Pass(0);
            Assert.That(progress.HasFinished, Is.True);
        }

        [Test]
        public void A_missed_start_and_finish_line_is_forgiven_too()
        {
            DriveLaps(1);
            Pass(1);
            Assert.That(events, Is.EqualTo(RaceEvents.LapStarted));
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));

            Pass(2, 3, 4, 5);
            DriveLaps(1);
            Pass(1);
            Assert.That(events, Is.EqualTo(RaceEvents.Finished));
            Assert.That(progress.FinishPosition, Is.EqualTo(1));
        }

        [Test]
        public void Whoever_left_out_many_has_to_go_back_to_the_second_of_them()
        {
            Pass(0, 5);
            Assert.That(progress.DueCheckpoint(ThreeLaps), Is.EqualTo(2));
            Pass(4);
            Assert.That(progress.HasMissedCheckpoint, Is.True);

            Pass(2);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
        }

        [Test]
        public void Turning_around_beside_a_Checkpoint_is_no_shortcut()
        {
            Pass(0, 1, 2, 3);
            PassBackwards(3, 1);
            Pass(2, 3);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Assert.That(progress.CheckpointsGoneBack, Is.Zero);

            PassBackwards(2);
            Pass(3);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Assert.That(progress.CheckpointsPassed, Is.EqualTo(4));
        }

        [Test]
        public void After_a_shortcut_the_lap_counts_once_the_missed_part_has_been_driven()
        {
            Pass(0, 1, 4);
            Assert.That(progress.HasMissedCheckpoint, Is.True);
            Assert.That(events, Is.EqualTo(RaceEvents.CheckpointMissed));

            Pass(3);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Assert.That(events, Is.EqualTo(RaceEvents.BackOnTrack));

            Pass(4, 5, 0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void On_the_way_back_the_missed_Checkpoint_counts_in_either_direction()
        {
            Pass(0, 1, 4);
            PassBackwards(4);
            Assert.That(progress.HasMissedCheckpoint, Is.True);

            PassBackwards(3);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Assert.That(events, Is.EqualTo(RaceEvents.BackOnTrack));

            // Turns around and comes through it once more.
            Pass(3, 4, 5);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Pass(0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void Whoever_passed_the_missed_Checkpoint_backwards_can_turn_around_beside_it()
        {
            Pass(0, 1, 4);
            PassBackwards(4, 3);
            Pass(4, 5, 0);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void Whoever_passed_the_missed_Checkpoint_backwards_is_not_ahead_of_it()
        {
            Pass(0, 1, 4);
            PassBackwards(4, 3);
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(2));
            Assert.That(progress.CheckpointsPassed - progress.CheckpointsGoneBack, Is.EqualTo(3));
        }

        [Test]
        public void Whoever_has_missed_the_finish_line_finishes_on_the_way_back()
        {
            DriveLaps(3);
            Pass(2);
            Assert.That(progress.HasFinished, Is.False);

            PassBackwards(2, 1);
            Assert.That(progress.HasFinished, Is.True);
        }

        [Test]
        public void A_shortcut_past_more_than_half_a_lap_is_noticed_too()
        {
            Pass(0, 5);
            Assert.That(progress.HasMissedCheckpoint, Is.True);
        }

        [Test]
        public void Turning_around_for_most_of_a_lap_is_no_shortcut()
        {
            Pass(0, 1, 2, 3, 4);
            PassBackwards(4, 3, 2, 1);
            Pass(1);
            Assert.That(progress.HasMissedCheckpoint, Is.False);

            Pass(2, 3, 4, 5, 0);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void Rolling_back_before_the_start_is_no_shortcut()
        {
            PassBackwards(5);
            Pass(5);
            Assert.That(progress.HasMissedCheckpoint, Is.False);
        }

        [Test]
        public void Driving_backwards_does_not_count_as_a_lap()
        {
            Pass(0);
            for (var lap = 0; lap < 4; lap++) PassBackwards(0, 5, 4, 3, 2, 1);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(1));

            PassBackwards(0);
            Pass(0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(1), "crossing the line again is no lap either");
        }

        [Test]
        public void Turning_around_for_a_moment_costs_nothing()
        {
            Pass(0, 1, 2);
            PassBackwards(2, 1);
            Pass(1, 2);
            Assert.That(progress.HasMissedCheckpoint, Is.False);

            Pass(3, 4, 5, 0);
            Assert.That(progress.LapOf(ThreeLaps), Is.EqualTo(2));
        }

        [Test]
        public void Repeating_a_step_from_the_same_state_gives_the_same_result()
        {
            DriveLaps(1);
            foreach (var facts in new[] { default, Facts(0), Facts(3), Facts(0, backwards: true) })
            {
                var before = progress;
                var first = RaceRules.Step(ThreeLaps, Underway, progress, facts, Second);
                var repeated = RaceRules.Step(ThreeLaps, Underway, progress, facts, Second);

                Assert.That(repeated, Is.EqualTo(first));
                Assert.That(progress, Is.EqualTo(before), "the old state can be used again");
            }
        }
    }
}
