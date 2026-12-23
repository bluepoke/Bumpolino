using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Drives a Vehicle into every kind of Loose Obstacle in the test area, faster than real time.</summary>
    public class LooseObstacleTests
    {
        static readonly string[] Kinds = { "Crate", "Barrel" };

        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            yield return TestScene.Load();
            vehicle = TestScene.FindVehicle();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Is_pushed_away_and_stays_where_it_lands([ValueSource(nameof(Kinds))] string kind)
        {
            var obstacle = PlaceInFrontOfVehicle(kind);

            Drive(new VehicleInput { Throttle = 1f }, seconds: 1f);
            Drive(new VehicleInput { Handbrake = true }, seconds: 3f);
            Drive(new VehicleInput { Throttle = -1f }, seconds: 1f);
            Drive(new VehicleInput { Handbrake = true }, seconds: 3f);
            var landed = obstacle.position;
            Drive(new VehicleInput { Handbrake = true }, seconds: 5f);

            TestContext.WriteLine($"pushed {Vector3.Distance(landed, TestScene.OpenGround):F1} m");
            Assert.That(Vector3.Distance(landed, TestScene.OpenGround), Is.InRange(3f, 20f), "pushed away");
            Assert.That(Vector3.Distance(obstacle.position, landed), Is.LessThan(0.01f), "stays");
            Assert.That(obstacle.IsSleeping(), Is.True, "costs nothing while it lies there");
        }

        [Test]
        public void Hardly_slows_a_Vehicle_down([ValueSource(nameof(Kinds))] string kind)
        {
            PlaceInFrontOfVehicle(kind);
            var slowest = float.MaxValue;
            Drive(new VehicleInput { Throttle = 1f }, seconds: 0.5f);
            for (var i = 0; i < 60; i++)
            {
                var before = vehicle.ForwardSpeed;
                Drive(new VehicleInput { Throttle = 1f }, seconds: TestScene.DeltaTime);
                slowest = Mathf.Min(slowest, vehicle.ForwardSpeed / before);
            }

            TestContext.WriteLine($"keeps {slowest:P0} of its speed");
            Assert.That(slowest, Is.InRange(0.75f, 0.999f));
        }

        Rigidbody PlaceInFrontOfVehicle(string kind)
        {
            var obstacle = Object.FindObjectsByType<LooseObstacle>().First(candidate => candidate.name.StartsWith(kind)).GetComponent<Rigidbody>();
            TestScene.Place(obstacle, TestScene.OpenGround, heading: 0f);
            TestScene.Place(vehicle, TestScene.OpenGround + new Vector3(-9f, 0f, 0f), heading: 90f);
            return obstacle;
        }

        void Drive(VehicleInput input, float seconds) => TestScene.Simulate(seconds, (vehicle, input));
    }
}
