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

        static readonly PowerUp[] AllKinds = { PowerUp.Turbo, PowerUp.OilSlick, PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.BoxingGlove, PowerUp.Magnet, PowerUp.BeeSwarm, PowerUp.ScareHorn, PowerUp.Swap };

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
            var good = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }.Select(howFarBack => DrawnBy(howFarBack).Count(IsGood) / (float)Draws).ToArray();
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

        [TestCase(PowerUp.Turbo, 2)]
        [TestCase(PowerUp.GiantCar, 2)]
        [TestCase(PowerUp.BoxingGlove, 2)]
        [TestCase(PowerUp.Magnet, 2)]
        [TestCase(PowerUp.BeeSwarm, 2)]
        [TestCase(PowerUp.Swap, 2)]
        [TestCase(PowerUp.OilSlick, 1)]
        [TestCase(PowerUp.Shield, 1)]
        [TestCase(PowerUp.JumpSpring, 1)]
        [TestCase(PowerUp.ScareHorn, 1)]
        public void The_last_one_finds_the_good_ones_about_twice_as_often_as_the_others(PowerUp kind, int times)
        {
            // Six good ones that count twice and four others make 16 shares.
            var share = DrawnBy(howFarBack: 1f).Count(found => found == kind) / (float)Draws;
            Assert.That(share, Is.EqualTo(times / 16f).Within(0.01f));
        }

        [Test]
        public void What_a_contest_leaves_out_is_never_drawn_and_the_rest_stays_fair([Values(0f, 0.5f, 1f)] float howFarBack, [Values(1, 3, 8)] int count)
        {
            // Beginning at the end, where good ones and others are left out in different numbers.
            var leftOut = AllKinds.Skip(AllKinds.Length - count).ToArray();
            var drawn = DrawnBy(howFarBack, leftOut);
            Assert.That(drawn.Intersect(leftOut), Is.Empty);
            Assert.That(drawn.Distinct(), Is.EquivalentTo(AllKinds.Except(leftOut)));
            foreach (var isGood in new[] { true, false })
            {
                var counts = AllKinds.Except(leftOut).Where(kind => IsGood(kind) == isGood).Select(kind => drawn.Count(found => found == kind)).ToArray();
                if (counts.Length > 0) Assert.That(counts.Max() - counts.Min(), Is.LessThanOrEqualTo(2), "equally often among themselves");
            }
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
        public void The_magnet_lasts_three_seconds_and_ends_when_it_lets_go_or_nobody_drives()
        {
            Assert.That(SecondsOf(PowerUp.Magnet, state => state.HasMagnet), Is.EqualTo(3f).Within(0.1f));

            var (state, _) = PowerUpRules.Step(Carrying(PowerUp.Magnet), isButtonDown: true, canUse: true, StepTime);
            Assert.That(PowerUpRules.LetGo(state).HasMagnet, Is.False);
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: false, StepTime);
            Assert.That(state.HasMagnet, Is.False);
        }

        [Test]
        public void The_bees_bother_the_Driver_for_four_seconds_after_their_flight()
        {
            var state = PowerUpRules.SendBees(default, 1f, 2f, 3f);
            Assert.That(state.HasBees, Is.False, "on their way");
            Assert.That(state.AreBeesComing, Is.True);
            var (coming, bothering) = CountBees(state);
            Assert.That(coming, Is.InRange(0.5f, 2f), "s on their way");
            Assert.That(bothering, Is.EqualTo(4f).Within(0.1f), "s");
        }

        [Test]
        public void A_shield_keeps_the_bees_away()
        {
            var bothered = AfterFlight(PowerUpRules.SendBees(Carrying(PowerUp.Shield), 0f, 0f, 0f));
            Assert.That(bothered.HasBees, Is.True);
            var (shielded, _) = PowerUpRules.Step(bothered, isButtonDown: true, canUse: true, StepTime);
            Assert.That(shielded.HasBees, Is.False, "helps at once");
            Assert.That(CountBees(PowerUpRules.SendBees(shielded, 0f, 0f, 0f)).bothering, Is.Zero);
        }

        [Test]
        public void The_bees_leave_a_Vehicle_without_a_Driver()
        {
            var state = AfterFlight(PowerUpRules.SendBees(default, 0f, 0f, 0f));
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: false, StepTime);
            Assert.That(state.HasBees, Is.False);
        }

        [Test]
        public void More_bees_stay_for_as_long_as_the_first_ones_and_need_no_flight()
        {
            var state = AfterFlight(PowerUpRules.SendBees(default, 0f, 0f, 0f));
            (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, 2f);
            state = PowerUpRules.SendBees(state, 0f, 0f, 0f);
            Assert.That(state.HasBees, Is.True, "still");
            Assert.That(CountBees(state).bothering, Is.EqualTo(4f).Within(0.1f), "s");
        }

        [Test]
        public void The_scare_horn_takes_the_foot_off_the_accelerator_for_half_a_second()
        {
            var state = PowerUpRules.Scare(default);
            var seconds = 0f;
            for (; state.IsScared && seconds < 60f; seconds += StepTime) (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, StepTime);
            Assert.That(seconds, Is.EqualTo(0.5f).Within(0.05f));

            var (shielded, _) = PowerUpRules.Step(Carrying(PowerUp.Shield), isButtonDown: true, canUse: true, StepTime);
            Assert.That(PowerUpRules.Scare(shielded).IsScared, Is.False, "with a shield");
        }

        [Test]
        public void The_scare_horn_chases_bees_away_wherever_it_is_heard()
        {
            var bothered = AfterFlight(PowerUpRules.SendBees(Carrying(PowerUp.ScareHorn), 0f, 0f, 0f));
            Assert.That(PowerUpRules.Scare(bothered).HasBees, Is.False, "from others");
            var (user, _) = PowerUpRules.Step(bothered, isButtonDown: true, canUse: true, StepTime);
            Assert.That(user.HasBees, Is.False, "from its user");

            var (hurried, _) = PowerUpRules.Step(PowerUpRules.SendBees(Carrying(PowerUp.ScareHorn), 0f, 0f, 0f), isButtonDown: true, canUse: true, StepTime);
            Assert.That(hurried.AreBeesComing, Is.False, "also on their way");
        }

        [Test]
        public void The_scare_horn_is_noticed_by_the_others_in_exactly_one_step([Values] bool othersStepFirst)
        {
            // Every Vehicle steps once in each step, always in the same order.
            var state = Carrying(PowerUp.ScareHorn);
            var noticed = 0;
            for (var i = 0; i < 120; i++)
            {
                if (othersStepFirst && PowerUpRules.HasJustSoundedHorn(state)) noticed++;
                (state, _) = PowerUpRules.Step(state, isButtonDown: i > 3, canUse: true, StepTime);
                if (!othersStepFirst && PowerUpRules.HasJustSoundedHorn(state)) noticed++;
            }
            Assert.That(noticed, Is.EqualTo(1));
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
            var state = PowerUpRules.Slip(AfterFlight(PowerUpRules.SendBees(Carrying(PowerUp.Shield), 0f, 0f, 0f)));
            state.SecondsLeftOfTurbo = 1f;
            state.SecondsLeftOfGiant = 3f;
            state.SecondsLeftOfMagnet = 2f;
            state.SecondsLeftOfScare = 0.4f;
            state = PowerUpRules.AfterReset(state);
            Assert.That(state.IsSlipping || state.HasTurbo || state.HasMagnet || state.HasBees || state.IsScared, Is.False);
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
        public void Repeating_a_step_gives_the_same_result([Values(PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.BoxingGlove, PowerUp.Magnet, PowerUp.BeeSwarm, PowerUp.ScareHorn)] PowerUp kind)
        {
            var state = Carrying(kind);
            for (var i = 0; i < 500; i++)
            {
                var next = PowerUpRules.Step(state, i % 7 < 3, canUse: true, StepTime);
                Assert.That(PowerUpRules.Step(state, i % 7 < 3, canUse: true, StepTime), Is.EqualTo(next));
                state = next.state;
            }
        }

        // 100 for each kind.
        const int Draws = 1000;

        static PowerUp[] DrawnBy(float howFarBack, params PowerUp[] leftOut) =>
            Enumerable.Range(0, Draws).Select(i => PowerUpRules.Draw((i + 0.5f) / Draws, howFarBack, leftOut)).ToArray();

        static bool IsGood(PowerUp kind) => kind is PowerUp.Turbo or PowerUp.GiantCar or PowerUp.BoxingGlove or PowerUp.Magnet or PowerUp.BeeSwarm or PowerUp.Swap;

        static PowerUpState AfterFlight(PowerUpState state)
        {
            for (var i = 0; i < 600 && state.AreBeesComing; i++) (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, StepTime);
            return state;
        }

        /// <returns>s for which the bees are on their way, and for which they bother the Driver.</returns>
        static (float coming, float bothering) CountBees(PowerUpState state)
        {
            var (coming, bothering) = (0f, 0f);
            for (var i = 0; i < 1200; i++)
            {
                if (state.AreBeesComing) coming += StepTime;
                if (state.HasBees) bothering += StepTime;
                (state, _) = PowerUpRules.Step(state, isButtonDown: false, canUse: true, StepTime);
            }
            return (coming, bothering);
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
