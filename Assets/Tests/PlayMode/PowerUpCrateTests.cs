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
    /// <summary>Where the Power-Up Crate of the race circuit appears, faster than real time.</summary>
    public class PowerUpCrateTests
    {
        Track track;
        PowerUpCrate crate;
        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit", withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            crate = Object.FindObjectsByType<PowerUpCrate>().Single();
            vehicle = TestScene.Join();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void The_next_one_appears_a_few_seconds_after_it_was_taken()
        {
            Take();
            Assert.That(crate.IsThere, Is.False);
            Assert.That(SecondsUntilBack(), Is.InRange(2f, 6f));
        }

        [Test]
        public void Every_one_appears_at_another_free_place_on_the_road()
        {
            var places = new List<Vector3>();
            for (var i = 0; i < 60; i++)
            {
                Take();
                SecondsUntilBack();
                var place = crate.transform.position;
                var point = track.NearestPoint(place);
                Assert.That(Mathf.Abs(Vector3.Dot(place - track.CentreLine[point], track.RightAt(point))), Is.LessThan(track.RoadWidth / 2f - 1f), "on the road");
                Assert.That(Vector3.Dot(place - track.CentreLine[point], track.UpAt(point)), Is.EqualTo(1.1f).Within(0.2f), "m above it");
                Assert.That(Object.FindObjectsByType<Obstacle>().Min(obstacle => Vector3.Distance(obstacle.transform.position, place)), Is.GreaterThan(3f), "clear of Obstacles");
                Assert.That(Vector3.Distance(vehicle.transform.position, place), Is.GreaterThan(4f), "nobody is there already");
                places.Add(place);
            }
            Assert.That(places.Distinct().Count(), Is.EqualTo(places.Count));
            var quarters = places.Select(place => track.NearestPoint(place) * 4 / track.CentreLine.Count).Distinct();
            Assert.That(quarters.Count(), Is.EqualTo(4), "all around the Track");
        }

        [Test]
        public void The_last_one_finds_slightly_better_ones_than_the_first_one()
        {
            var other = TestScene.Join();
            var race = Object.FindAnyObjectByType<Race>();
            Random.InitState(1);
            var leading = GoodOnes();
            (vehicle, other) = (other, vehicle);
            var last = GoodOnes();
            Assert.That(race.PositionOf(vehicle), Is.EqualTo(2));
            TestContext.WriteLine($"{leading} and {last} of 200");
            Assert.That(last, Is.InRange(leading + 25, leading + 100));
        }

        /// <summary>How many out of 200 crates.</summary>
        int GoodOnes()
        {
            var count = 0;
            for (var i = 0; i < 200; i++)
            {
                Take();
                SecondsUntilBack();
                if (vehicle.GetComponent<PowerUps>().State.Carried is PowerUp.Turbo or PowerUp.GiantCar or PowerUp.BoxingGlove or PowerUp.Magnet or PowerUp.BeeSwarm or PowerUp.Swap) count++;
            }
            return count;
        }

        void Take()
        {
            // Finds its first place.
            crate.Step(TestScene.DeltaTime);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.Accept(default);
            TestScene.Place(vehicle, crate.transform.position, heading: 0f);
            crate.Step(TestScene.DeltaTime);
            Assert.That(powerUps.State.Carried, Is.Not.EqualTo(PowerUp.None));
        }

        float SecondsUntilBack()
        {
            var seconds = 0f;
            for (; !crate.IsThere && seconds < 20f; seconds += TestScene.DeltaTime) crate.Step(TestScene.DeltaTime);
            return seconds;
        }
    }
}
