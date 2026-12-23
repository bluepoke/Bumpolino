using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Resets Vehicles on a Track with six Checkpoints, 0 being the start and finish line.</summary>
    public class ResetRuleTests
    {
        const float Second = 1f;

        static readonly RaceConfiguration ThreeLaps = new RaceConfiguration(laps: 3, checkpoints: 6);

        RaceProgress progress;
        RaceEvents events;

        [SetUp]
        public void LineUp() => progress = default;

        [Test]
        public void A_helpless_Vehicle_is_Reset_after_two_seconds()
        {
            BeHelpless(1.9f);
            Assert.That(events, Is.EqualTo(RaceEvents.None));

            BeHelpless(0.1f);
            Assert.That(events, Is.EqualTo(RaceEvents.Reset));
        }

        [Test]
        public void After_a_Reset_the_two_seconds_begin_again()
        {
            BeHelpless(2f);
            BeHelpless(1.9f);
            Assert.That(events, Is.EqualTo(RaceEvents.None));

            BeHelpless(0.1f);
            Assert.That(events, Is.EqualTo(RaceEvents.Reset));
        }

        [Test]
        public void Whoever_gets_free_in_time_is_not_Reset()
        {
            BeHelpless(1.9f);
            Step(default, 0.1f);
            BeHelpless(1.9f);
            Assert.That(events, Is.EqualTo(RaceEvents.None));
        }

        [Test]
        public void A_Reset_leads_to_the_last_Checkpoint_passed()
        {
            Pass(0, 1, 2);
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(2));

            Pass(3, 4, 5, 0);
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(0));
        }

        [Test]
        public void A_Reset_before_the_start_line_leads_to_the_Checkpoint_behind_it() =>
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(5));

        [Test]
        public void Whoever_has_turned_around_is_not_taken_forward_again()
        {
            Pass(0, 1, 2, 3);
            PassBackwards(3, 2);
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(1));
        }

        [Test]
        public void A_shortcut_is_undone()
        {
            Pass(0, 1, 4);
            Assert.That(progress.HasMissedCheckpoint, Is.True);

            BeHelpless(2f);
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(1));
            Assert.That(progress.HasMissedCheckpoint, Is.False);
        }

        [Test]
        public void A_Reset_changes_nothing_about_laps_and_Checkpoints()
        {
            Pass(0, 1, 2, 3, 4, 5, 0, 1);
            PassBackwards(1);
            var before = progress;

            BeHelpless(2f);
            Assert.That(progress, Is.EqualTo(before));
        }

        [Test]
        public void A_Vehicle_is_Reset_after_the_finish_too()
        {
            for (var lap = 0; lap < 3; lap++) Pass(0, 1, 2, 3, 4, 5);
            Pass(0);
            Assert.That(progress.HasFinished, Is.True);

            BeHelpless(2f);
            Assert.That(events, Is.EqualTo(RaceEvents.Reset));
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(0));
        }

        [Test]
        public void Repeating_a_step_from_the_same_state_gives_the_same_result()
        {
            Pass(0, 1);
            BeHelpless(1.9f);
            var before = progress;
            var facts = new StepFacts { IsHelpless = true };
            var first = RaceRules.Step(ThreeLaps, progress, facts, 0.2f);

            Assert.That(first.events, Is.EqualTo(RaceEvents.Reset));
            Assert.That(RaceRules.Step(ThreeLaps, progress, facts, 0.2f), Is.EqualTo(first));
            Assert.That(progress, Is.EqualTo(before), "the old state can be used again");
        }

        void BeHelpless(float seconds) => Step(new StepFacts { IsHelpless = true }, seconds);

        void Pass(params int[] checkpoints)
        {
            foreach (var checkpoint in checkpoints) Step(new StepFacts { PassedCheckpoint = checkpoint }, Second);
        }

        void PassBackwards(params int[] checkpoints)
        {
            foreach (var checkpoint in checkpoints) Step(new StepFacts { PassedCheckpoint = checkpoint, Backwards = true }, Second);
        }

        void Step(StepFacts facts, float seconds) => (progress, events) = RaceRules.Step(ThreeLaps, progress, facts, seconds);
    }
}
