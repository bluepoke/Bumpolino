using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    public class BumpRuleTests
    {
        const float StepTime = 1f / 60f;

        [Test]
        public void Whoever_stands_still_is_Bumped_and_not_the_one_driving_into_them()
        {
            Assert.That(BumpsAfter(new Impact(ownSpeed: 0f, othersSpeed: 12f)), Is.EqualTo(1));
            Assert.That(BumpsAfter(new Impact(ownSpeed: 12f, othersSpeed: 0f)), Is.Zero);
        }

        [Test]
        public void Whoever_is_rammed_from_behind_while_driving_is_Bumped()
        {
            Assert.That(BumpsAfter(new Impact(ownSpeed: -10f, othersSpeed: 20f)), Is.EqualTo(1));
            Assert.That(BumpsAfter(new Impact(ownSpeed: 20f, othersSpeed: -10f)), Is.Zero);
        }

        [Test]
        public void Both_are_Bumped_when_they_run_into_each_other_equally_fast()
        {
            Assert.That(BumpsAfter(new Impact(ownSpeed: 10f, othersSpeed: 11f)), Is.EqualTo(1));
            Assert.That(BumpsAfter(new Impact(ownSpeed: 11f, othersSpeed: 10f)), Is.EqualTo(1));
        }

        [Test]
        public void Whoever_did_most_of_the_driving_has_rammed_the_other()
        {
            Assert.That(BumpRules.HasRammed(new Impact(ownSpeed: 30f, othersSpeed: 0f)), Is.True);
            Assert.That(BumpRules.HasRammed(new Impact(ownSpeed: 0f, othersSpeed: 30f)), Is.False);
            Assert.That(BumpRules.HasRammed(new Impact(ownSpeed: 15f, othersSpeed: 15f)), Is.False, "nobody more than the other");
        }

        [Test]
        public void A_light_touch_is_no_Bump()
        {
            Assert.That(BumpsAfter(new Impact(ownSpeed: 0f, othersSpeed: 2f)), Is.Zero);
            Assert.That(BumpsAfter(new Impact(ownSpeed: -18f, othersSpeed: 20f)), Is.Zero, "at high speed, but hardly faster");
        }

        [Test]
        public void Bouncing_against_each_other_is_a_single_Bump()
        {
            var hit = new Impact(ownSpeed: 0f, othersSpeed: 12f);
            var state = BumpRules.Step(default, hit, StepTime);
            state = Wait(state, seconds: 0.3f);
            state = BumpRules.Step(state, hit, StepTime);
            Assert.That(state.BumpsTaken, Is.EqualTo(1));

            state = Wait(state, seconds: 1.5f);
            state = BumpRules.Step(state, hit, StepTime);
            Assert.That(state.BumpsTaken, Is.EqualTo(2), "a new one later");
        }

        static int BumpsAfter(Impact impact) => BumpRules.Step(default, impact, StepTime).BumpsTaken;

        static BumpState Wait(BumpState state, float seconds)
        {
            for (var passed = 0f; passed < seconds; passed += StepTime) state = BumpRules.Step(state, null, StepTime);
            return state;
        }
    }
}
