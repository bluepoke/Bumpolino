using System.Collections;
using Bumpolino.Presentation;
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
            Assert.That(MetresPushed(distance: 4f, throttle: 0.08f, seconds: 1.5f), Is.GreaterThan(0.05f), "was touched");
            yield return null;

            Assert.That(IsSwearing(bumped) || IsSwearing(bumping), Is.False);
        }

        [UnityTest]
        public IEnumerator A_tail_that_swings_around_can_Bump_too()
        {
            yield return null;
            TestScene.Place(bumped, TestScene.OpenGround, heading: 0f);
            TestScene.Place(bumping, TestScene.OpenGround + new Vector3(-2.9f, 0f, 0f), heading: 0f);
            bumping.GetComponent<Rigidbody>().angularVelocity = new Vector3(0f, 7f, 0f);
            TestScene.Simulate(0.4f, (bumping, default), (bumped, default));
            yield return null;

            Assert.That(IsSwearing(bumped), Is.True);
            Assert.That(IsSwearing(bumping), Is.False);
        }

        [UnityTest]
        public IEnumerator Bumps_from_before_a_PC_joined_are_not_replayed()
        {
            var justSeen = Object.Instantiate(bumped, TestScene.OpenGround + Vector3.right * 8f, Quaternion.identity);
            var counter = justSeen.GetComponent<BumpCounter>();
            // The Vehicle can be shown before the Host's count is handed over.
            yield return null;
            counter.Accept(5);
            yield return null;
            Assert.That(IsSwearing(justSeen), Is.False);

            counter.Accept(6);
            yield return null;
            Assert.That(IsSwearing(justSeen), Is.True);
            Assert.That(justSeen.GetComponentInChildren<TextMesh>().text, Is.EqualTo("#@%!"));
        }

        static bool IsSwearing(Vehicle vehicle) => vehicle.GetComponent<SwearingDriver>().IsSwearing;

        float MetresPushedBy(float weight)
        {
            var stats = Object.Instantiate(bumped.Stats);
            stats.weight = weight;
            bumping.Stats = stats;
            return MetresPushed();
        }

        float MetresPushed(float distance = 9f, float throttle = 1f, float seconds = 1.2f)
        {
            TestScene.Place(bumped, TestScene.OpenGround, heading: 90f);
            TestScene.Place(bumping, TestScene.OpenGround + new Vector3(0f, 0f, -distance), heading: 0f);
            TestScene.Simulate(seconds, (bumping, new VehicleInput { Throttle = throttle }), (bumped, default));
            return bumped.GetComponent<Rigidbody>().position.z - TestScene.OpenGround.z;
        }
    }
}
