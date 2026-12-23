using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Drives a Vehicle into every kind of Loose Obstacle in the test area, faster than real time.</summary>
    public class LooseObstacleTests
    {
        const float DeltaTime = 1f / 60f;
        static readonly Vector3 OpenGround = new Vector3(-25f, 0.75f, -8f);
        static readonly string[] Kinds = { "Crate", "Barrel" };

        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            yield return SceneManager.LoadSceneAsync("TestArea");
            Physics.simulationMode = SimulationMode.Script;
            vehicle = Object.FindAnyObjectByType<Vehicle>();
            vehicle.GetComponent<PlayerControls>().enabled = false;
        }

        [TearDown]
        public void RestorePhysics() => Physics.simulationMode = SimulationMode.FixedUpdate;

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

            TestContext.WriteLine($"pushed {Vector3.Distance(landed, OpenGround):F1} m");
            Assert.That(Vector3.Distance(landed, OpenGround), Is.InRange(3f, 20f), "pushed away");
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
                Drive(new VehicleInput { Throttle = 1f }, seconds: DeltaTime);
                slowest = Mathf.Min(slowest, vehicle.ForwardSpeed / before);
            }

            TestContext.WriteLine($"keeps {slowest:P0} of its speed");
            Assert.That(slowest, Is.InRange(0.75f, 0.999f));
        }

        Rigidbody PlaceInFrontOfVehicle(string kind)
        {
            var obstacle = Object.FindObjectsByType<LooseObstacle>().First(candidate => candidate.name.StartsWith(kind)).GetComponent<Rigidbody>();
            Place(obstacle, OpenGround, heading: 0f);
            Place(vehicle.GetComponent<Rigidbody>(), OpenGround + new Vector3(-9f, 0f, 0f), heading: 90f);
            return obstacle;
        }

        void Drive(VehicleInput input, float seconds)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / DeltaTime); step++)
            {
                vehicle.Step(input, DeltaTime);
                Physics.Simulate(DeltaTime);
            }
        }

        static void Place(Rigidbody body, Vector3 position, float heading)
        {
            body.position = position;
            body.rotation = Quaternion.Euler(0f, heading, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
    }
}
