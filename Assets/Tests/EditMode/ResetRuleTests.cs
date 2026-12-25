using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Decides when a Vehicle is Reset and where to.</summary>
    public class ResetRuleTests : RaceRuleTests
    {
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
        public void Pausing_between_attempts_to_get_free_does_not_start_again()
        {
            BeHelpless(1.5f);
            Step(new StepFacts { Mobility = Mobility.Waiting }, 10f);
            Assert.That(events, Is.EqualTo(RaceEvents.None), "waiting alone leads nowhere");

            BeHelpless(0.5f);
            Assert.That(events, Is.EqualTo(RaceEvents.Reset));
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
            DriveLaps(3);
            Pass(0);
            Assert.That(progress.HasFinished, Is.True);

            BeHelpless(2f);
            Assert.That(events, Is.EqualTo(RaceEvents.Reset));
            Assert.That(progress.LastCheckpoint(ThreeLaps), Is.EqualTo(0));
        }

        [Test]
        public void A_Vehicle_is_Reset_when_the_Race_is_over_too()
        {
            Pass(0, 1);
            var over = new RaceClock { Phase = RacePhase.Over };
            (progress, events) = RaceRules.Step(ThreeLaps, over, progress, new StepFacts { Mobility = Mobility.Helpless }, 2f);
            Assert.That(events, Is.EqualTo(RaceEvents.Reset));
        }

        [Test]
        public void Repeating_a_step_from_the_same_state_gives_the_same_result()
        {
            Pass(0, 1);
            BeHelpless(1.9f);
            var before = progress;
            var facts = new StepFacts { Mobility = Mobility.Helpless };
            var first = RaceRules.Step(ThreeLaps, Underway, progress, facts, 0.2f);

            Assert.That(first.events, Is.EqualTo(RaceEvents.Reset));
            Assert.That(RaceRules.Step(ThreeLaps, Underway, progress, facts, 0.2f), Is.EqualTo(first));
            Assert.That(progress, Is.EqualTo(before), "the old state can be used again");
        }

        void BeHelpless(float seconds) => Step(new StepFacts { Mobility = Mobility.Helpless }, seconds);
    }
}
