using System.Collections;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Lets two Vehicles of the test area run into each other, faster than real time.</summary>
    public class BumpTests
    {
        Vehicle bumping;
        Vehicle bumped;

        [UnitySetUp]
        public IEnumerator LoadTestAreaWithTwoVehicles()
        {
            yield return TestScene.Load();
            bumping = TestScene.FindVehicle();
            bumped = Object.Instantiate(bumping);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void A_Bump_from_the_side_pushes_the_other_Vehicle_off_its_line()
        {
            var pushed = MetresPushed();

            TestContext.WriteLine($"pushed {pushed:F1} m");
            Assert.That(pushed, Is.InRange(1.5f, 15f));
            Assert.That((bumped.GetComponent<Rigidbody>().rotation * Vector3.up).y, Is.GreaterThan(0.8f), "stays on its wheels");
        }

        [Test]
        public void A_heavy_Vehicle_pushes_harder_than_a_light_one()
        {
            Assert.That(MetresPushedBy(weight: 1600f), Is.GreaterThan(MetresPushedBy(weight: 600f) * 1.2f));
        }

        [UnityTest]
        public IEnumerator Only_the_Driver_who_was_Bumped_swears()
        {
            yield return null;
            Assert.That(IsSwearing(bumped), Is.False, "not before the Bump");

            MetresPushed();
            yield return null;
            Assert.That(IsSwearing(bumped), Is.True);
            Assert.That(IsSwearing(bumping), Is.False);

            yield return new WaitForSeconds(2.5f);
            Assert.That(IsSwearing(bumped), Is.False, "calms down");
        }

        [UnityTest]
        public IEnumerator Nobody_swears_at_a_light_touch()
        {
            TestScene.Place(bumped, TestScene.OpenGround, heading: 90f);
            TestScene.Place(bumping, TestScene.OpenGround + new Vector3(0f, 0f, -4f), heading: 0f);
            TestScene.Simulate(1.5f, (bumping, new VehicleInput { Throttle = 0.08f }), (bumped, default));
            yield return null;

            Assert.That(bumped.GetComponent<Rigidbody>().position.z, Is.GreaterThan(TestScene.OpenGround.z + 0.05f), "was touched");
            Assert.That(IsSwearing(bumped) || IsSwearing(bumping), Is.False);
        }

        static bool IsSwearing(Vehicle vehicle) => vehicle.GetComponentInChildren<TextMesh>() is { text: "#@%!" };

        float MetresPushedBy(float weight)
        {
            var stats = Object.Instantiate(bumped.Stats);
            stats.weight = weight;
            bumping.Stats = stats;
            return MetresPushed();
        }

        float MetresPushed()
        {
            TestScene.Place(bumped, TestScene.OpenGround, heading: 90f);
            TestScene.Place(bumping, TestScene.OpenGround + new Vector3(0f, 0f, -9f), heading: 0f);
            TestScene.Simulate(1.2f, (bumping, new VehicleInput { Throttle = 1f }), (bumped, default));
            return bumped.GetComponent<Rigidbody>().position.z - TestScene.OpenGround.z;
        }
    }
}
