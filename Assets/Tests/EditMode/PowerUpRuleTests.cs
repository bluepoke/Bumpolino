using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Bumpolino.Tests
{
    public class PowerUpRuleTests
    {
        const float StepTime = 1f / 60f;

        static readonly PowerUp[] AllKinds = { PowerUp.Turbo, PowerUp.OilSlick, PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.BoxingGlove };

        [Test]
        public void In_the_middle_of_the_field_every_kind_is_drawn_equally_often()
        {
            var drawn = DrawnBy(howFarBack: 0.5f);
            foreach (var kind in AllKinds)
                Assert.That(drawn.Count(found => found == kind), Is.EqualTo(100).Within(1), kind.ToString());
        }

        [Test]
        public void Whoever_is_further_back_gets_slightly_better_ones()
        {
            var good = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }.Select(howFarBack => DrawnBy(howFarBack).Count(IsGood) / 600f).ToArray();
            Assert.That(good, Is.Ordered);
            Assert.That(good[4] - good[0], Is.InRange(0.2f, 0.4f), "noticeable, but no more");
        }

        [Test]
        public void Everybody_can_get_every_kind([Values(0f, 1f)] float howFarBack)
        {
            var drawn = DrawnBy(howFarBack);
            foreach (var kind in AllKinds)
                Assert.That(drawn.Count(found => found == kind), Is.GreaterThan(50), kind.ToString());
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
        public void A_giant_car_grows_and_shrinks_bit_by_bit()
        {
            Assert.That(PowerUpRules.SizeOf(default), Is.EqualTo(1f));
            var (state, _) = PowerUpRules.Step(Carrying(PowerUp.GiantCar), isButtonDown: true, canUse: true, StepTime);
            var sizes = new List<float> { 1f };
            for (var i = 0; i < 600; i++)
            {
                sizes.Add(PowerUpRules.SizeOf(state));
                (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, StepTime);
            }
            Assert.That(sizes.Max(), Is.InRange(1.4f, 2f));
            Assert.That(sizes.Count(size => size == sizes.Max()) * StepTime, Is.InRange(3f, 8f), "seconds as a giant");
            Assert.That(sizes.Last(), Is.EqualTo(1f));
            Assert.That(sizes.Zip(sizes.Skip(1), (before, after) => Mathf.Abs(after - before)).Max(), Is.LessThan(0.05f), "never jumps");
        }

        [Test]
        public void A_giant_car_that_becomes_one_again_does_not_shrink_in_between()
        {
            var (state, _) = PowerUpRules.Step(Carrying(PowerUp.GiantCar), isButtonDown: true, canUse: true, StepTime);
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, 2f);
            var size = PowerUpRules.SizeOf(state);
            (state, _) = PowerUpRules.Step(PowerUpRules.Collect(state, PowerUp.GiantCar), isButtonDown: true, canUse: true, StepTime);
            Assert.That(PowerUpRules.SizeOf(state), Is.EqualTo(size).Within(0.001f));
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, 4f);
            Assert.That(PowerUpRules.SizeOf(state), Is.EqualTo(size).Within(0.001f), "starts anew");
        }

        [Test]
        public void A_giant_car_shrinks_at_once_when_the_Driver_is_ejected()
        {
            var (state, _) = PowerUpRules.Step(Carrying(PowerUp.GiantCar), isButtonDown: true, canUse: true, StepTime);
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, 1f);
            var size = PowerUpRules.SizeOf(state);
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: false, StepTime);
            Assert.That(PowerUpRules.SizeOf(state), Is.EqualTo(size).Within(0.05f), "bit by bit");
            for (var i = 0; i < 40; i++) (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: false, StepTime);
            Assert.That(PowerUpRules.SizeOf(state), Is.EqualTo(1f));
        }

        [Test]
        public void What_would_have_no_effect_is_kept()
        {
            var (state, used) = PowerUpRules.Step(Carrying(PowerUp.BoxingGlove), isButtonDown: true, canUse: true, StepTime, isUseful: false);
            Assert.That(used, Is.EqualTo(PowerUp.None));
            Assert.That(state.Carried, Is.EqualTo(PowerUp.BoxingGlove));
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
            state.SecondsLeftOfGiant = 3f;
            state = PowerUpRules.AfterReset(state);
            Assert.That(state.IsSlipping || state.HasTurbo, Is.False);
            Assert.That(PowerUpRules.SizeOf(state), Is.EqualTo(1f), "needs no more room than others");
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
        public void Repeating_a_step_gives_the_same_result([Values(PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.BoxingGlove)] PowerUp kind)
        {
            var state = Carrying(kind);
            for (var i = 0; i < 500; i++)
            {
                var next = PowerUpRules.Step(state, i % 7 < 3, canUse: true, StepTime);
                Assert.That(PowerUpRules.Step(state, i % 7 < 3, canUse: true, StepTime), Is.EqualTo(next));
                state = next.state;
            }
        }

        static PowerUp[] DrawnBy(float howFarBack) => Enumerable.Range(0, 600).Select(i => PowerUpRules.Draw((i + 0.5f) / 600f, howFarBack)).ToArray();

        static bool IsGood(PowerUp kind) => kind is PowerUp.Turbo or PowerUp.GiantCar or PowerUp.BoxingGlove;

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
