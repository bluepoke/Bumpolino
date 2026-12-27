using System.Collections.Generic;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    public class EjectionRuleTests
    {
        const float StepTime = 1f / 60f;

        static readonly Impact Violent = new Impact(ownSpeed: 20f, othersSpeed: 20f);

        [Test]
        public void Driving_fast_into_a_fixed_Obstacle_is_a_Crash()
        {
            Assert.That(IsCrash(new Impact(ownSpeed: 20f, othersSpeed: 0f, othersShareOfWeight: 1f)), Is.True);
            Assert.That(IsCrash(new Impact(ownSpeed: 8f, othersSpeed: 0f, othersShareOfWeight: 1f)), Is.False, "too slow");
        }

        [Test]
        public void Vehicles_that_drive_towards_each_other_Crash_but_one_that_rams_another_only_Bumps_it()
        {
            Assert.That(IsCrash(new Impact(ownSpeed: 20f, othersSpeed: 20f)), Is.True);
            Assert.That(IsCrash(new Impact(ownSpeed: 0f, othersSpeed: 25f)), Is.False);
            Assert.That(IsCrash(new Impact(ownSpeed: 25f, othersSpeed: 0f)), Is.False);
        }

        [Test]
        public void A_heavy_Vehicle_ejects_the_Driver_of_a_light_one_and_not_its_own()
        {
            Assert.That(IsCrash(new Impact(ownSpeed: 0f, othersSpeed: 22f, othersShareOfWeight: 0.72f)), Is.True);
            Assert.That(IsCrash(new Impact(ownSpeed: 22f, othersSpeed: 0f, othersShareOfWeight: 0.28f)), Is.False);
        }

        [Test]
        public void An_Ejection_goes_through_all_phases_in_about_four_seconds()
        {
            var (phases, secondsOut) = Eject(stepsToRun: 45);
            Assert.That(phases, Is.EqualTo(new[]
            {
                EjectionPhase.Flying, EjectionPhase.GettingUp, EjectionPhase.RunningBack, EjectionPhase.ClimbingIn, EjectionPhase.Protected, EjectionPhase.Seated
            }));
            Assert.That(secondsOut, Is.InRange(3.7f, 4.4f));
        }

        [Test]
        public void An_Ejection_never_takes_longer_than_five_seconds()
        {
            var (phases, secondsOut) = Eject(stepsToRun: int.MaxValue);
            Assert.That(phases, Does.Contain(EjectionPhase.ClimbingIn));
            Assert.That(secondsOut, Is.InRange(4f, 5f));
        }

        [Test]
        public void The_Driver_hurries_when_the_Vehicle_is_far_away()
        {
            var state = new EjectionState { Phase = EjectionPhase.RunningBack, SecondsSinceCrash = 3.1f };
            var near = EjectionRules.SpeedToRun(state, metres: 5f);
            var far = EjectionRules.SpeedToRun(state, metres: 40f);
            Assert.That(far, Is.GreaterThan(near));
            Assert.That(state.SecondsSinceCrash + 40f / far, Is.LessThan(4.6f), "still in time to climb in");
        }

        [Test]
        public void Nobody_is_ejected_again_while_out_or_for_three_seconds_afterwards()
        {
            var state = EjectionRules.Begin(Violent);
            var secondsProtected = 0f;
            while (state.Phase != EjectionPhase.Seated)
            {
                Assert.That(EjectionRules.IsCrash(state, Violent), Is.False, state.Phase.ToString());
                if (state.Phase == EjectionPhase.Protected) secondsProtected += StepTime;
                state = EjectionRules.Step(state, hasReachedVehicle: true, StepTime);
            }
            Assert.That(secondsProtected, Is.EqualTo(3f).Within(0.1f));
            Assert.That(EjectionRules.IsCrash(state, Violent), Is.True, "afterwards");
        }

        [Test]
        public void A_Reset_brings_the_Driver_back_at_once_and_protects_them()
        {
            var state = EjectionRules.CutShort(EjectionRules.Step(EjectionRules.Begin(Violent), false, StepTime));
            Assert.That(state.IsDriverOut, Is.False);
            Assert.That(state.Phase, Is.EqualTo(EjectionPhase.Protected));
            Assert.That(EjectionRules.CutShort(default), Is.EqualTo(default(EjectionState)), "nothing to do for one who sits");
        }

        [Test]
        public void How_hard_the_Crash_was_is_known_until_the_Driver_sits_again()
        {
            var state = EjectionRules.Begin(Violent);
            while (state.IsDriverOut)
            {
                Assert.That(state.Jolt, Is.EqualTo(20f));
                state = EjectionRules.Step(state, hasReachedVehicle: true, StepTime);
            }
        }

        [Test]
        public void Repeating_a_step_gives_the_same_result()
        {
            var state = EjectionRules.Begin(Violent);
            for (var i = 0; i < 400; i++)
            {
                var next = EjectionRules.Step(state, i > 150, StepTime);
                Assert.That(EjectionRules.Step(state, i > 150, StepTime), Is.EqualTo(next));
                state = next;
            }
        }

        static bool IsCrash(Impact impact) => EjectionRules.IsCrash(default, impact);

        /// <param name="stepsToRun">After how many steps of running the Driver reaches the Vehicle.</param>
        static (List<EjectionPhase> phases, float secondsOut) Eject(int stepsToRun)
        {
            var state = EjectionRules.Begin(Violent);
            var phases = new List<EjectionPhase> { state.Phase };
            var secondsOut = 0f;
            while (state.Phase != EjectionPhase.Seated)
            {
                if (state.IsDriverOut) secondsOut += StepTime;
                state = EjectionRules.Step(state, state.Phase == EjectionPhase.RunningBack && stepsToRun-- <= 0, StepTime);
                if (phases[phases.Count - 1] != state.Phase) phases.Add(state.Phase);
            }
            return (phases, secondsOut);
        }
    }
}
