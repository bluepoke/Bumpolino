using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Who gets the Bee Swarm in a Race and in a Derby, faster than real time.</summary>
    public class BeeSwarmTests
    {
        static readonly VehicleInput UsePowerUp = new VehicleInput { UsePowerUp = true };

        Contest contest;
        Vehicle[] vehicles;

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator In_a_Race_the_bees_fly_to_the_first_one_and_to_nobody_else()
        {
            yield return LoadRace();
            var bumped = new List<Vehicle>();
            foreach (var vehicle in vehicles) vehicle.GetComponent<BumpCounter>().Bumped += bumped.Add;
            Use(vehicles[2]);
            Assert.That(StateOf(vehicles[2]).Carried, Is.EqualTo(PowerUp.None), "is used");
            Assert.That(vehicles.Select(vehicle => StateOf(vehicle).AreBeesComing), Is.EqualTo(new[] { true, false, false }));
            var state = StateOf(vehicles[0]);
            Assert.That(Vector3.Distance(new Vector3(state.BeesFromX, state.BeesFromY, state.BeesFromZ), vehicles[2].transform.position), Is.LessThan(2f), "m from where they were sent off");

            Simulate(1.5f);
            Assert.That(vehicles.Select(vehicle => StateOf(vehicle).HasBees), Is.EqualTo(new[] { true, false, false }));
            Simulate(4f);
            Assert.That(StateOf(vehicles[0]).HasBees, Is.False, "are gone");
            Assert.That(bumped, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Whoever_is_first_keeps_the_bees()
        {
            yield return LoadRace();
            Use(vehicles[0]);
            Assert.That(StateOf(vehicles[0]).Carried, Is.EqualTo(PowerUp.BeeSwarm));
            Assert.That(vehicles.Any(vehicle => StateOf(vehicle).AreBeesComing), Is.False);
        }

        [UnityTest]
        public IEnumerator A_second_Bee_Swarm_is_kept_until_the_bees_of_the_first_one_have_arrived()
        {
            yield return LoadRace();
            Use(vehicles[2]);
            Use(vehicles[1]);
            Assert.That(StateOf(vehicles[1]).Carried, Is.EqualTo(PowerUp.BeeSwarm));
            Simulate(1.5f);
            Assert.That(StateOf(vehicles[0]).HasBees, Is.True);
            Simulate(2f);
            Use(vehicles[1]);
            Assert.That(StateOf(vehicles[1]).Carried, Is.EqualTo(PowerUp.None), "is used");
            Simulate(2.5f);
            Assert.That(StateOf(vehicles[0]).HasBees, Is.True, "for longer");
        }

        [UnityTest]
        public IEnumerator A_shield_that_is_still_there_when_the_bees_arrive_keeps_them_away()
        {
            yield return LoadRace();
            vehicles[0].GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 3f });
            Use(vehicles[1]);
            Assert.That(StateOf(vehicles[1]).Carried, Is.EqualTo(PowerUp.None));
            for (var i = 0; i < 30; i++)
            {
                Simulate(0.1f);
                Assert.That(StateOf(vehicles[0]).HasBees, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator In_a_Race_the_bees_leave_out_whoever_has_finished()
        {
            yield return LoadRace();
            contest.Accept(vehicles[0], new RaceProgress { FinishPosition = 1 }, 1);
            Use(vehicles[2]);
            Assert.That(vehicles.Select(vehicle => StateOf(vehicle).AreBeesComing), Is.EqualTo(new[] { false, true, false }));
        }

        [UnityTest]
        public IEnumerator In_a_Derby_the_bees_fly_to_whoever_has_the_most_points_and_give_none()
        {
            yield return TestScene.Load("Scrapyard");
            TestScene.LeaveOutPowerUpCrates();
            contest = Object.FindAnyObjectByType<Derby>();
            var derby = (Derby)contest;
            vehicles = new[] { TestScene.Join(), TestScene.Join(), TestScene.Join() };
            TestScene.StartRace(contest);
            Use(vehicles[1]);
            Assert.That(StateOf(vehicles[1]).Carried, Is.EqualTo(PowerUp.BeeSwarm), "is kept while nobody has any points");

            derby.Accept(vehicles[0], new DerbyScore { Points = 2 });
            derby.Accept(vehicles[2], new DerbyScore { Points = 5 });
            contest.Step(TestScene.DeltaTime);
            Simulate(TestScene.DeltaTime);
            Use(vehicles[1]);
            Assert.That(vehicles.Select(vehicle => StateOf(vehicle).AreBeesComing), Is.EqualTo(new[] { false, false, true }));
            Simulate(2f);
            Assert.That(vehicles.Select(vehicle => derby.ScoreOf(vehicle).Points), Is.EqualTo(new[] { 2, 0, 5 }));
        }

        /// <summary>Three Vehicles that stand on the road one behind the other.</summary>
        IEnumerator LoadRace()
        {
            yield return TestScene.Load("RaceCircuit");
            TestScene.LeaveOutPowerUpCrates();
            contest = Object.FindAnyObjectByType<Race>();
            vehicles = new[] { TestScene.Join(), TestScene.Join(), TestScene.Join() };
            TestScene.StartRace(contest);
            for (var i = 0; i < 3; i++) TestScene.PlaceOnRoad(((Race)contest).Track, vehicles[i], 60f - 15f * i);
            contest.Step(TestScene.DeltaTime);
            Assert.That(contest.Standings, Is.EqualTo(vehicles));
        }

        void Use(Vehicle user)
        {
            user.GetComponent<PowerUps>().TryCollect(PowerUp.BeeSwarm);
            TestScene.Simulate(TestScene.DeltaTime, vehicles.Select(vehicle => (vehicle, vehicle == user ? UsePowerUp : default)).ToArray());
        }

        void Simulate(float seconds) => TestScene.Simulate(seconds, vehicles.Select(vehicle => (vehicle, default(VehicleInput))).ToArray());

        static PowerUpState StateOf(Vehicle vehicle) => vehicle.GetComponent<PowerUps>().State;
    }
}
