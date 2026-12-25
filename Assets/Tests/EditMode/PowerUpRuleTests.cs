using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    public class PowerUpRuleTests
    {
        const float StepTime = 1f / 60f;

        [Test]
        public void Every_kind_is_drawn_equally_often()
        {
            var drawn = Enumerable.Range(0, 300).Select(i => PowerUpRules.Draw(i / 299f)).ToArray();
            foreach (var kind in new[] { PowerUp.Turbo, PowerUp.OilSlick, PowerUp.Shield })
                Assert.That(drawn.Count(found => found == kind), Is.EqualTo(100).Within(1), kind.ToString());
        }

        [Test]
        public void A_Vehicle_that_carries_one_does_not_collect_a_second_one()
        {
            var state = PowerUpRules.Collect(default, PowerUp.Turbo);
            Assert.That(PowerUpRules.HasRoom(state), Is.False);
            Assert.That(PowerUpRules.Collect(state, PowerUp.Shield).Carried, Is.EqualTo(PowerUp.Turbo));
        }

        [Test]
        public void Can_be_used_once()
        {
            var state = Carrying(PowerUp.Turbo);
            PowerUp used;
            (state, used) = PowerUpRules.Step(state, isButtonDown: true, canUse: true, StepTime);
            Assert.That(used, Is.EqualTo(PowerUp.Turbo));
            Assert.That(PowerUpRules.HasRoom(state), Is.True, "has room again");

            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, StepTime);
            (_, used) = PowerUpRules.Step(state, isButtonDown: true, canUse: true, StepTime);
            Assert.That(used, Is.EqualTo(PowerUp.None));
        }

        [Test]
        public void Holding_the_button_does_not_use_what_is_collected_meanwhile()
        {
            var (state, _) = PowerUpRules.Step(default, isButtonDown: true, canUse: true, StepTime);
            state = PowerUpRules.Collect(state, PowerUp.Shield);
            PowerUp used;
            (state, used) = PowerUpRules.Step(state, isButtonDown: true, canUse: true, StepTime);
            Assert.That(used, Is.EqualTo(PowerUp.None));

            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, StepTime);
            (_, used) = PowerUpRules.Step(state, isButtonDown: true, canUse: true, StepTime);
            Assert.That(used, Is.EqualTo(PowerUp.Shield), "pressed again");
        }

        [Test]
        public void Stays_with_a_Vehicle_that_may_not_use_it_yet()
        {
            var (state, used) = PowerUpRules.Step(Carrying(PowerUp.Turbo), isButtonDown: true, canUse: false, StepTime);
            Assert.That(used, Is.EqualTo(PowerUp.None));
            Assert.That(state.Carried, Is.EqualTo(PowerUp.Turbo));
        }

        [Test]
        public void Turbo_and_shield_last_a_few_seconds()
        {
            Assert.That(SecondsOf(PowerUp.Turbo, state => state.HasTurbo), Is.InRange(1.5f, 4f));
            Assert.That(SecondsOf(PowerUp.Shield, state => state.IsShielded), Is.InRange(4f, 8f));
        }

        [Test]
        public void The_turbo_ends_when_the_Driver_is_ejected()
        {
            var (state, _) = PowerUpRules.Step(Carrying(PowerUp.Turbo), isButtonDown: true, canUse: true, StepTime);
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: false, StepTime);
            Assert.That(state.HasTurbo, Is.False);
        }

        [Test]
        public void A_shield_protects_from_oil_slicks()
        {
            var slipping = PowerUpRules.Slip(Carrying(PowerUp.Shield));
            Assert.That(slipping.IsSlipping, Is.True);

            var (shielded, _) = PowerUpRules.Step(slipping, isButtonDown: true, canUse: true, StepTime);
            Assert.That(shielded.IsSlipping, Is.False, "helps at once");
            Assert.That(PowerUpRules.Slip(shielded).IsSlipping, Is.False);
        }

        [Test]
        public void A_Reset_ends_what_makes_driving_wild_and_leaves_the_rest()
        {
            var state = PowerUpRules.Slip(Carrying(PowerUp.Shield));
            state.SecondsLeftOfTurbo = 1f;
            state = PowerUpRules.AfterReset(state);
            Assert.That(state.IsSlipping || state.HasTurbo, Is.False);
            Assert.That(state.Carried, Is.EqualTo(PowerUp.Shield));
        }

        [Test]
        public void A_crate_is_back_a_short_time_after_it_was_taken()
        {
            var untilBack = PowerUpRules.StepCrate(0f, isTaken: true, StepTime);
            var seconds = 0f;
            for (; untilBack > 0f && seconds < 60f; seconds += StepTime) untilBack = PowerUpRules.StepCrate(untilBack, isTaken: false, StepTime);
            Assert.That(seconds, Is.InRange(3f, 10f));
        }

        [Test]
        public void Repeating_a_step_gives_the_same_result()
        {
            var state = Carrying(PowerUp.Shield);
            for (var i = 0; i < 500; i++)
            {
                var next = PowerUpRules.Step(state, i % 7 < 3, canUse: true, StepTime);
                Assert.That(PowerUpRules.Step(state, i % 7 < 3, canUse: true, StepTime), Is.EqualTo(next));
                state = next.state;
            }
        }

        static PowerUpState Carrying(PowerUp kind) => PowerUpRules.Collect(default, kind);

        static float SecondsOf(PowerUp kind, System.Func<PowerUpState, bool> hasEffect)
        {
            var (state, _) = PowerUpRules.Step(Carrying(kind), isButtonDown: true, canUse: true, StepTime);
            var seconds = 0f;
            for (; hasEffect(state) && seconds < 60f; seconds += StepTime) (state, _) = PowerUpRules.Step(state, isButtonDown: true, canUse: true, StepTime);
            return seconds;
        }
    }
}
