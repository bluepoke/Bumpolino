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
            yield return TestArea.Load();
            bumping = TestArea.FindVehicle();
            bumped = Object.Instantiate(bumping);
        }

        [TearDown]
        public void RestorePhysics() => TestArea.RestorePhysics();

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

        float MetresPushedBy(float weight)
        {
            var stats = Object.Instantiate(bumped.Stats);
            stats.weight = weight;
            bumping.Stats = stats;
            return MetresPushed();
        }

        float MetresPushed()
        {
            TestArea.Place(bumped, TestArea.OpenGround, heading: 90f);
            TestArea.Place(bumping, TestArea.OpenGround + new Vector3(0f, 0f, -9f), heading: 0f);
            TestArea.Simulate(1.2f, (bumping, new VehicleInput { Throttle = 1f }), (bumped, default));
            return bumped.GetComponent<Rigidbody>().position.z - TestArea.OpenGround.z;
        }
    }
}
