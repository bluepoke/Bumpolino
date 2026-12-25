using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>From the first Player who joins to the end of the Race.</summary>
    public class StartAndEndTests
    {
        const float Tick = 1f / 60f;

        RaceClock clock;

        [SetUp]
        public void WaitForPlayers() => clock = default;

        [Test]
        public void Nothing_happens_until_somebody_joins()
        {
            Wait(60f, vehicles: 0);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Gathering));
        }

        [Test]
        public void The_lights_begin_five_seconds_after_the_last_Player_has_joined()
        {
            Join(vehicles: 1);
            Wait(4f, vehicles: 1);
            Assert.That(clock.SecondsLeft, Is.EqualTo(1f).Within(0.05f));

            Join(vehicles: 2);
            Wait(4.8f, vehicles: 2);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Gathering), "gives the next one time too");

            Wait(0.3f, vehicles: 2);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Lights));
        }

        [Test]
        public void Three_red_lights_come_on_a_second_apart_before_the_green_one_starts_the_Race()
        {
            clock.Phase = RacePhase.Lights;
            foreach (var lights in new[] { 1, 2, 3 })
            {
                Wait(0.5f);
                Assert.That(clock.RedLights, Is.EqualTo(lights));
                Assert.That(clock.IsRunning, Is.False);
                Wait(0.5f);
            }
            Wait(0.05f);
            Assert.That(clock.RedLights, Is.Zero);
            Assert.That(clock.IsRunning, Is.True);
        }

        [Test]
        public void Somebody_who_joins_while_the_lights_are_on_does_not_delay_the_start()
        {
            clock.Phase = RacePhase.Lights;
            Wait(2f);
            Join(vehicles: 4);
            Wait(1.05f);
            Assert.That(clock.IsRunning, Is.True);
        }

        [Test]
        public void The_Race_goes_on_as_long_as_nobody_has_finished()
        {
            clock.Phase = RacePhase.Underway;
            Wait(600f);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Underway));
        }

        [Test]
        public void The_others_have_30_seconds_left_once_the_winner_has_finished()
        {
            clock.Phase = RacePhase.Underway;
            Wait(80f);
            Wait(10f, finished: 1);
            Assert.That(clock.SecondsLeft, Is.EqualTo(20f).Within(0.1f));

            // Whoever comes in second gives nobody more time.
            Wait(19.8f, finished: 2);
            Assert.That(clock.IsRunning, Is.True);

            Wait(0.3f, finished: 2);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));
        }

        [Test]
        public void The_Race_ends_as_soon_as_everyone_has_finished([Values(1, 3)] int vehicles)
        {
            clock.Phase = RacePhase.Underway;
            Wait(80f, vehicles);
            if (vehicles > 1) Wait(5f, vehicles, finished: vehicles - 1);
            Assert.That(clock.IsRunning, Is.True);

            Wait(2 * Tick, vehicles, finished: vehicles);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));

            Wait(60f, vehicles, finished: vehicles);
            Assert.That(clock.Phase, Is.EqualTo(RacePhase.Over));
        }

        [Test]
        public void Repeating_a_step_from_the_same_state_gives_the_same_result([Values] RacePhase phase)
        {
            clock = new RaceClock { Phase = phase, SecondsInPhase = 2.99f };
            var facts = new RaceFacts { Vehicles = 3, Finished = 1 };
            Assert.That(RaceRules.StepClock(clock, facts, Tick), Is.EqualTo(RaceRules.StepClock(clock, facts, Tick)));
        }

        void Join(int vehicles) => clock = RaceRules.StepClock(clock, new RaceFacts { Vehicles = vehicles, SomebodyJoinedOrChose = true }, Tick);

        void Wait(float seconds, int vehicles = 3, int finished = 0)
        {
            for (var i = 0; i < seconds / Tick; i++) clock = RaceRules.StepClock(clock, new RaceFacts { Vehicles = vehicles, Finished = finished }, Tick);
        }
    }
}
