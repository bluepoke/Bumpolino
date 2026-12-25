using System;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Accelerating at the right moment of the traffic-light start. Times count from the green light.</summary>
    public class StartBoostTests : RaceRuleTests
    {
        const float Tick = 1f / 60f;
        const float Beginning = -3f;

        [Test]
        public void Accelerating_as_the_light_turns_green_gives_a_Start_Boost([Values(-0.1f, 0f, 0.25f)] float pressedAt)
        {
            Assert.That(BoostAfterPressing(time => time >= pressedAt), Is.GreaterThan(0.5f));
        }

        [Test]
        public void Accelerating_too_early_or_too_late_does_not([Values(-2f, -0.4f, 0.6f, 5f)] float pressedAt)
        {
            Assert.That(BoostAfterPressing(time => time >= pressedAt), Is.Zero);
        }

        [Test]
        public void Holding_the_throttle_since_before_the_lights_does_not()
        {
            Assert.That(BoostAfterPressing(_ => true), Is.Zero);
        }

        [Test]
        public void Pressing_again_and_again_does_not()
        {
            Assert.That(BoostAfterPressing(time => time % 0.1f > 0.05f || time % 0.1f < 0f), Is.Zero);
        }

        [Test]
        public void Trying_the_throttle_while_others_still_join_does_no_harm()
        {
            var gathering = new RaceClock { Phase = RacePhase.Gathering, SecondsInPhase = 1f };
            (progress, _) = RaceRules.Step(ThreeLaps, gathering, progress, new StepFacts { Accelerates = true }, Tick);
            Assert.That(BoostAfterPressing(time => time >= 0f), Is.GreaterThan(0.5f));
        }

        [Test]
        public void The_Start_Boost_is_short_and_comes_only_once()
        {
            Assert.That(BoostAfterPressing(time => time >= 0f && time % 2f < 1f), Is.LessThan(2f));
        }

        /// <returns>For how many seconds after the green light the Vehicle is boosted.</returns>
        float BoostAfterPressing(Func<float, bool> accelerates)
        {
            var boosted = 0f;
            var announced = false;
            for (var time = Beginning; time < 6f; time += Tick)
            {
                var clock = time < 0f
                    ? new RaceClock { Phase = RacePhase.Lights, SecondsInPhase = time - Beginning }
                    : new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = time };
                (progress, events) = RaceRules.Step(ThreeLaps, clock, progress, new StepFacts { Accelerates = accelerates(time) }, Tick);
                announced |= events.HasFlag(RaceEvents.StartBoost);
                if (clock.IsRunning && progress.SecondsLeftOfStartBoost > 0f) boosted += Tick;
            }
            Assert.That(announced, Is.EqualTo(boosted > 0f));
            return boosted;
        }
    }
}
