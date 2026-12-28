using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>A Race over five laps of 400 m, so 2000 m in all and 1280 m with one tank.</summary>
    public class FuelTests
    {
        const float Tick = 1f / 60f;
        const float RacePace = 25f;

        static readonly RaceConfiguration WithRefuelling = new RaceConfiguration(laps: 5, checkpoints: 20, metresPerLap: 400f, hasRefuelling: true);
        static readonly RaceConfiguration WithoutRefuelling = new RaceConfiguration(laps: 5, checkpoints: 20, metresPerLap: 400f, hasRefuelling: false);
        static readonly RaceClock Underway = new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = 60f };

        RaceProgress progress;

        [SetUp]
        public void LineUp() => progress = default;

        [Test]
        public void A_Race_starts_with_a_full_tank()
        {
            Assert.That(progress.Fuel, Is.EqualTo(1f));
            Assert.That(progress.IsLowOnFuel, Is.False);
            Assert.That(progress.IsLimping, Is.False);
        }

        [Test]
        public void A_full_tank_lasts_for_about_60_percent_of_the_Race()
        {
            Drive(1150f);
            Assert.That(progress.IsLimping, Is.False);

            Drive(150f);
            Assert.That(progress.IsLimping, Is.True);
            Assert.That(progress.Fuel, Is.Zero);
        }

        [Test]
        public void In_an_endless_Race_a_tank_lasts_as_long_as_in_a_usual_one()
        {
            var endless = new RaceConfiguration(RaceConfiguration.Endless, checkpoints: 20, metresPerLap: 400f, hasRefuelling: true);
            Assert.That(endless.MetresPerTank, Is.EqualTo(WithRefuelling.MetresPerTank));
        }

        [Test]
        public void Fuel_depends_on_the_distance_and_not_on_the_speed([Values(3f, 25f)] float speed)
        {
            Drive(640f, speed);
            Assert.That(progress.Fuel, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void Fuel_is_low_before_the_tank_is_empty()
        {
            Drive(800f);
            Assert.That(progress.IsLowOnFuel, Is.False);

            Drive(200f);
            Assert.That(progress.IsLowOnFuel, Is.True);
            Assert.That(progress.IsLimping, Is.False);
        }

        [Test]
        public void An_empty_tank_is_filled_in_the_Pit_Lane_while_standing_or_driving_slowly([Values(0f, 8f)] float speed)
        {
            Drive(1300f);
            Refuel(6f, speed);

            Assert.That(progress.Fuel, Is.EqualTo(1f));
            Assert.That(progress.IsLowOnFuel, Is.False);
            Assert.That(progress.IsLimping, Is.False);
        }

        [Test]
        public void Rushing_through_the_Pit_Lane_does_not_refuel()
        {
            Drive(600f);
            Refuel(2f, RacePace);
            Assert.That(progress.Fuel, Is.LessThan(0.5f));
        }

        [Test]
        public void Standing_elsewhere_does_not_refuel()
        {
            Drive(600f);
            var before = progress.Fuel;
            Step(new StepFacts(), 10f);
            Assert.That(progress.Fuel, Is.EqualTo(before));
        }

        [Test]
        public void Leaving_the_Pit_Lane_early_leaves_a_partly_filled_tank()
        {
            Drive(1300f);
            Refuel(2f, 0f);
            var filled = progress.Fuel;
            Assert.That(filled, Is.InRange(0.3f, 0.7f));
            Assert.That(progress.IsLimping, Is.False);

            Drive(filled * 1280f - 20f);
            Assert.That(progress.IsLimping, Is.False);
            Drive(40f);
            Assert.That(progress.IsLimping, Is.True);
        }

        [Test]
        public void One_stop_is_enough_for_the_whole_Race([Values(850f, 1000f, 1150f)] float metresBeforeStop)
        {
            Drive(metresBeforeStop);
            Refuel(6f, 0f);
            Drive(2000f - metresBeforeStop);
            Assert.That(progress.IsLimping, Is.False);
        }

        [Test]
        public void One_stop_at_the_start_line_is_enough_for_any_number_of_laps_with_some_detours([Range(1, 10)] int laps)
        {
            const float metresPerLap = 415f;
            var race = new RaceConfiguration(laps, checkpoints: 20, metresPerLap: 400f, hasRefuelling: true);
            Drive(metresPerLap * (laps / 2), configuration: race);
            Refuel(6f, 0f);
            Drive(metresPerLap * (laps - laps / 2), configuration: race);
            Assert.That(progress.IsLimping, Is.False);
        }

        [Test]
        public void Nobody_gets_through_a_Race_of_several_laps_without_a_stop([Range(2, 10)] int laps)
        {
            Drive(350f * laps, configuration: new RaceConfiguration(laps, checkpoints: 20, metresPerLap: 400f, hasRefuelling: true));
            Assert.That(progress.IsLimping, Is.True);
        }

        [Test]
        public void Without_refuelling_no_fuel_is_used()
        {
            Drive(5000f, configuration: WithoutRefuelling);
            Assert.That(progress.Fuel, Is.EqualTo(1f));
            Assert.That(progress.IsLowOnFuel, Is.False);
            Assert.That(progress.IsLimping, Is.False);
        }

        [Test]
        public void Nobody_uses_fuel_before_the_green_light()
        {
            (progress, _) = RaceRules.Step(WithRefuelling, new RaceClock { Phase = RacePhase.Lights }, progress, new StepFacts { MetresDriven = 100f }, 1f);
            Assert.That(progress.Fuel, Is.EqualTo(1f));
        }

        [Test]
        public void An_empty_tank_does_not_matter_after_the_finish()
        {
            Drive(1300f);
            progress.FinishPosition = 1;
            Assert.That(progress.IsLimping, Is.False);
            Assert.That(progress.IsLowOnFuel, Is.False);
        }

        [Test]
        public void The_same_step_from_the_same_state_leads_to_the_same_fuel()
        {
            Drive(500f);
            var before = progress;
            Refuel(Tick, 5f);
            var first = progress;
            progress = before;
            Refuel(Tick, 5f);
            Assert.That(progress, Is.EqualTo(first));
        }

        void Drive(float metres, float speed = RacePace, RaceConfiguration? configuration = null)
        {
            for (var driven = 0f; driven < metres; driven += speed * Tick)
                (progress, _) = RaceRules.Step(configuration ?? WithRefuelling, Underway, progress, new StepFacts { MetresDriven = speed * Tick }, Tick);
        }

        void Refuel(float seconds, float speed)
        {
            for (var passed = 0f; passed < seconds; passed += Tick) Step(new StepFacts { MetresDriven = speed * Tick, IsInRefuellingBay = true }, Tick);
        }

        void Step(StepFacts facts, float seconds) => (progress, _) = RaceRules.Step(WithRefuelling, Underway, progress, facts, seconds);
    }
}
