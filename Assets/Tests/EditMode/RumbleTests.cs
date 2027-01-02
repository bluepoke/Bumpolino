using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    public class RumbleTests
    {
        const float FrameTime = 1f / 60f;

        // m/s
        const float WeakCrash = EjectionRules.WeakestCrash;
        const float ViolentCrash = 32f;

        Motors motors;
        Rumble rumble;

        [SetUp]
        public void TakeGamepad() => rumble = new Rumble(motors = new Motors());

        [Test]
        public void The_harder_the_Crash_the_stronger_it_rumbles()
        {
            var strengths = new[] { WeakCrash, 23f, ViolentCrash }.Select(StrengthOfCrash).ToArray();
            Assert.That(strengths, Is.Ordered.Ascending);
            Assert.That(strengths, Is.Unique);
            Assert.That(strengths[0], Is.GreaterThan(0.3f), "can be felt");
            Assert.That(strengths[2], Is.EqualTo(1f));
            Assert.That(StrengthOfCrash(60f), Is.EqualTo(1f), "no motor can do more");
        }

        [Test]
        public void It_fades_out_within_a_second_and_then_leaves_the_motors_alone()
        {
            rumble.FeelCrash(ViolentCrash);
            Pass(1f);
            Assert.That(motors.Set, Is.Ordered.Descending);
            Assert.That(motors.Set.Distinct().Count(), Is.GreaterThan(10), "not at once");
            Assert.That(motors.Set.Last(), Is.Zero);
            Assert.That(motors.Set.Count(strength => strength == 0f), Is.EqualTo(1));
        }

        [Test]
        public void A_lighter_hit_is_weaker_and_shorter_than_any_Crash_and_a_light_Bump_is_not_felt()
        {
            rumble.FeelHit(Rumble.WeakestHit - 0.1f);
            Pass(0.1f);
            Assert.That(motors.Set, Is.Empty);

            rumble.FeelHit(60f);
            Assert.That(motors.Set.Single(), Is.GreaterThan(0f).And.LessThan(StrengthOfCrash(WeakCrash)));
            Assert.That(SecondsUntilStill(() => rumble.FeelHit(60f)), Is.LessThan(SecondsUntilStill(() => rumble.FeelCrash(WeakCrash))));
        }

        [Test]
        public void A_harder_hit_is_felt_more()
        {
            rumble.FeelHit(Rumble.WeakestHit);
            var weak = motors.Set.Last();
            rumble.FeelHit(20f);
            Assert.That(motors.Set.Last(), Is.GreaterThan(weak));
        }

        [Test]
        public void A_hit_that_turns_out_to_be_a_Crash_grows_but_a_Crash_is_not_cut_short_by_a_hit()
        {
            rumble.FeelHit(20f);
            rumble.FeelCrash(ViolentCrash);
            Assert.That(motors.Set.Last(), Is.EqualTo(1f));
            Pass(0.05f);
            rumble.FeelHit(20f);
            Assert.That(motors.Set.Last(), Is.GreaterThan(0.7f));
            Assert.That(motors.Set.Skip(1), Is.Ordered.Descending);
        }

        [Test]
        public void It_can_be_stopped_at_any_time_and_rumbles_again_at_the_next_Crash()
        {
            rumble.Stop();
            Assert.That(motors.Set, Is.Empty, "was still anyway");

            rumble.FeelCrash(ViolentCrash);
            rumble.Stop();
            rumble.Stop();
            Pass(1f);
            Assert.That(motors.Set, Is.EqualTo(new[] { 1f, 0f }));

            rumble.FeelCrash(ViolentCrash);
            Assert.That(motors.Set.Last(), Is.EqualTo(1f));
        }

        static float StrengthOfCrash(float jolt)
        {
            var motors = new Motors();
            new Rumble(motors).FeelCrash(jolt);
            return motors.Set.Single();
        }

        float SecondsUntilStill(System.Action feel)
        {
            rumble.Stop();
            feel();
            var seconds = 0f;
            for (; motors.Set.Last() > 0f; seconds += FrameTime) rumble.Step(FrameTime);
            return seconds;
        }

        void Pass(float seconds)
        {
            for (var time = 0f; time < seconds; time += FrameTime) rumble.Step(FrameTime);
        }

        sealed class Motors : IRumbleMotors
        {
            public readonly List<float> Set = new List<float>();

            void IRumbleMotors.Set(float strength) => Set.Add(strength);
        }
    }
}
