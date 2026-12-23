using System.Collections;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Lets two Vehicles of the test area run into each other, faster than real time.</summary>
    public class BumpTests
    {
        const float DeltaTime = 1f / 60f;
        static readonly Vector3 OpenGround = new Vector3(-25f, 0.75f, -8f);

        Vehicle bumping;
        Vehicle bumped;

        [UnitySetUp]
        public IEnumerator LoadTestAreaWithTwoVehicles()
        {
            yield return SceneManager.LoadSceneAsync("TestArea");
            Physics.simulationMode = SimulationMode.Script;
            bumping = Object.FindAnyObjectByType<Vehicle>();
            bumping.GetComponent<PlayerControls>().enabled = false;
            bumped = Object.Instantiate(bumping);
        }

        [TearDown]
        public void RestorePhysics() => Physics.simulationMode = SimulationMode.FixedUpdate;

        [Test]
        public void A_Bump_from_the_side_pushes_the_other_Vehicle_off_its_line()
        {
            Place(bumped, OpenGround, heading: 90f);
            Place(bumping, OpenGround + new Vector3(0f, 0f, -9f), heading: 0f);

            Drive(new VehicleInput { Throttle = 1f }, default, seconds: 1.2f);

            var pushed = bumped.GetComponent<Rigidbody>().position.z - OpenGround.z;
            TestContext.WriteLine($"pushed {pushed:F1} m");
            Assert.That(pushed, Is.InRange(1.5f, 15f));
            Assert.That((bumped.GetComponent<Rigidbody>().rotation * Vector3.up).y, Is.GreaterThan(0.8f), "stays on its wheels");
        }

        [Test]
        public void A_heavy_Vehicle_pushes_harder_than_a_light_one()
        {
            Assert.That(MetresPushedBy(weight: 1600f), Is.GreaterThan(MetresPushedBy(weight: 600f) * 1.2f));
        }

        float MetresPushedBy(float weight)
        {
            var stats = Object.Instantiate(bumped.Stats);
            stats.weight = weight;
            bumping.Stats = stats;
            Place(bumped, OpenGround, heading: 90f);
            Place(bumping, OpenGround + new Vector3(0f, 0f, -9f), heading: 0f);
            Drive(new VehicleInput { Throttle = 1f }, default, seconds: 1.2f);
            return bumped.GetComponent<Rigidbody>().position.z - OpenGround.z;
        }

        void Drive(VehicleInput bumpingInput, VehicleInput bumpedInput, float seconds)
        {
            for (var time = 0f; time < seconds; time += DeltaTime)
            {
                bumping.Step(bumpingInput, DeltaTime);
                bumped.Step(bumpedInput, DeltaTime);
                Physics.Simulate(DeltaTime);
            }
        }

        static void Place(Vehicle vehicle, Vector3 position, float heading)
        {
            var body = vehicle.GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = Quaternion.Euler(0f, heading, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
    }
}
