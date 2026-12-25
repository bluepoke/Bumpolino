using System.Collections;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Ejects Drivers in the test area, faster than real time.</summary>
    public class CrashTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Vehicle vehicle;
        Vehicle other;
        Rigidbody body;
        Ejection ejection;

        [UnitySetUp]
        public IEnumerator LoadTestAreaWithTwoVehicles()
        {
            yield return TestScene.Load();
            vehicle = TestScene.FindVehicle();
            other = Object.Instantiate(vehicle);
            body = vehicle.GetComponent<Rigidbody>();
            ejection = vehicle.GetComponent<Ejection>();
            TestScene.Place(other, TestScene.OpenGround + new Vector3(18f, 0f, 10f), heading: 0f);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Both_Drivers_are_ejected_when_they_run_head_on_into_each_other()
        {
            CrashHeadOn();
            Assert.That(ejection.State.IsDriverOut, Is.True);
            Assert.That(other.GetComponent<Ejection>().State.IsDriverOut, Is.True);
        }

        [Test]
        public void A_fixed_Obstacle_ejects_whoever_hits_it_hard_and_not_whoever_touches_it()
        {
            CrashIntoBlock(speed: 6f);
            Assert.That(ejection.State.IsDriverOut, Is.False);

            CrashIntoBlock(speed: 20f);
            Assert.That(ejection.State.IsDriverOut, Is.True);
            var landing = ejection.DriverPlace - body.position;
            Assert.That(landing.z, Is.GreaterThan(3f), "out through the windscreen");
            Assert.That(ejection.DriverPlace.y, Is.EqualTo(0f).Within(0.3f), "on the ground");
        }

        [Test]
        public void A_driverless_Vehicle_rolls_to_a_stop_whatever_the_Player_does_and_can_be_driven_afterwards()
        {
            CrashIntoBlock(speed: 20f);
            var seconds = SecondsUntilSeated(FullThrottle, () => Assert.That(vehicle.ForwardSpeed, Is.LessThan(3f)));
            Assert.That(seconds, Is.InRange(2.7f, 4f));

            TestScene.Simulate(1.5f, (vehicle, new VehicleInput { Throttle = -1f }));
            Assert.That(vehicle.ForwardSpeed, Is.LessThan(-3f), "drives again");
        }

        [UnityTest]
        public IEnumerator The_Driver_of_a_Vehicle_that_is_rammed_from_behind_flies_ahead_of_it()
        {
            other.Model = AssetDatabase.LoadAssetAtPath<VehicleModel>("Assets/Vehicles/Pickup.asset");
            vehicle.Model = AssetDatabase.LoadAssetAtPath<VehicleModel>("Assets/Vehicles/Mini.asset");
            TestScene.Place(vehicle, TestScene.OpenGround, heading: 0f);
            TestScene.Place(other, TestScene.OpenGround + Vector3.back * 6f, heading: 0f);
            other.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * 27f;
            for (var step = 0; step < 60 && !ejection.State.IsDriverOut; step++) TestScene.Simulate(TestScene.DeltaTime, (vehicle, default), (other, default));
            Assert.That(ejection.State.IsDriverOut, Is.True, "was ejected");

            var driver = vehicle.transform.Find("Look/Driver");
            var before = body.position.z;
            while (ejection.State.Phase == EjectionPhase.Flying)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, default), (other, default));
                yield return null;
                Assert.That(driver.position.z, Is.GreaterThan(before - 0.01f), "never turns round");
                before = driver.position.z;
            }
            Assert.That(ejection.DriverPlace.z, Is.GreaterThan(body.position.z + 3f), "lands in front of it");
        }

        [Test]
        public void The_Driver_runs_after_a_Vehicle_that_was_pushed_away()
        {
            CrashIntoBlock(speed: 20f);
            TestScene.Simulate(1f, (vehicle, default));
            var before = ejection.DriverPlace;
            TestScene.Place(vehicle, body.position + new Vector3(14f, 0f, -12f), heading: 60f);
            var seconds = SecondsUntilSeated(default, () => { });

            Assert.That(seconds, Is.InRange(3f, 5f));
            Assert.That(Flat(ejection.DriverPlace, body.position), Is.LessThan(2.5f), "has arrived");
            Assert.That(Flat(ejection.DriverPlace, before), Is.GreaterThan(10f));
        }

        [Test]
        public void It_takes_five_seconds_at_most_even_if_the_Vehicle_never_stands_still()
        {
            CrashIntoBlock(speed: 20f);
            var seconds = SecondsUntilSeated(default, () => body.linearVelocity = new Vector3(0f, 0f, -14f));
            Assert.That(seconds, Is.InRange(4f, 5f));
        }

        [Test]
        public void The_Driver_is_not_ejected_again_for_three_seconds_afterwards()
        {
            CrashIntoBlock(speed: 20f);
            SecondsUntilSeated(default, () => { });
            CrashIntoBlock(speed: 20f);
            Assert.That(ejection.State.IsDriverOut, Is.False, "is protected");

            TestScene.Simulate(3f, (vehicle, default));
            CrashIntoBlock(speed: 20f);
            Assert.That(ejection.State.IsDriverOut, Is.True);
        }

        [Test]
        public void Vehicles_pass_through_a_Driver_on_foot()
        {
            CrashIntoBlock(speed: 20f);
            TestScene.Simulate(1.2f, (vehicle, default));
            Assert.That(ejection.State.Phase, Is.EqualTo(EjectionPhase.GettingUp));
            var place = ejection.DriverPlace;
            TestScene.Place(other, place + new Vector3(-6f, 0.75f, 0f), heading: 90f);
            other.GetComponent<Rigidbody>().linearVelocity = Vector3.right * 20f;
            TestScene.Simulate(0.6f, (vehicle, default), (other, FullThrottle));

            Assert.That(other.GetComponent<Rigidbody>().position.x, Is.GreaterThan(place.x + 4f));
            Assert.That(other.ForwardSpeed, Is.GreaterThan(18f), "is not slowed down");
            Assert.That(Flat(ejection.DriverPlace, place), Is.LessThan(0.1f), "is not pushed");
        }

        [Test]
        public void A_Reset_during_an_Ejection_leaves_a_Vehicle_that_can_be_driven()
        {
            CrashIntoBlock(speed: 20f);
            TestScene.Simulate(0.4f, (vehicle, default));
            vehicle.PlaceAt(TestScene.OpenGround + Vector3.right * 6f, Quaternion.identity);
            Assert.That(vehicle.IsDriverless, Is.False);
            TestScene.Simulate(1f, (vehicle, FullThrottle));
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator The_Driver_is_seen_outside_of_the_Vehicle_and_sits_in_it_again_afterwards()
        {
            var driver = vehicle.transform.Find("Look/Driver");
            yield return null;
            var seat = driver.localPosition;
            CrashIntoBlock(speed: 20f);
            TestScene.Simulate(1.5f, (vehicle, default));
            yield return null;
            Assert.That(Flat(driver.position, body.position), Is.GreaterThan(3f));
            Assert.That(driver.position.y - ejection.DriverPlace.y, Is.InRange(0.3f, 1.8f));
            Assert.That(vehicle.GetComponent<SwearingDriver>().IsSwearing, Is.False, "too dazed to swear");

            SecondsUntilSeated(default, () => { });
            yield return null;
            Assert.That(driver.localPosition, Is.EqualTo(seat));
            Assert.That(driver.localRotation, Is.EqualTo(Quaternion.identity));
        }

        [Test]
        public void A_PC_that_takes_over_what_the_Host_decided_goes_through_the_same_sequence()
        {
            CrashIntoBlock(speed: 20f);
            TestScene.Simulate(1f, (vehicle, default));
            TestScene.Place(other, body.position, heading: 0f);
            Physics.IgnoreCollision(vehicle.GetComponentInChildren<Collider>(), other.GetComponentInChildren<Collider>());
            var copy = other.GetComponent<Ejection>();
            copy.Accept(ejection.State, ejection.DriverPlace, ejection.DriverFacing);
            for (var step = 0; step < 300; step++)
            {
                // Both Vehicles stand still, so that only the Ejection matters.
                ejection.Step(TestScene.DeltaTime);
                copy.Step(TestScene.DeltaTime);
                Assert.That(copy.State, Is.EqualTo(ejection.State));
                Assert.That(Vector3.Distance(copy.DriverPlace, ejection.DriverPlace), Is.LessThan(0.2f));
                Assert.That(Mathf.DeltaAngle(copy.DriverFacing, ejection.DriverFacing), Is.EqualTo(0f).Within(5f));
            }
            Assert.That(copy.TryBegin(new Impact(20f, 20f)), Is.False, "only the Host starts one");
        }

        void CrashHeadOn()
        {
            TestScene.Place(vehicle, TestScene.OpenGround + Vector3.back * 6f, heading: 0f);
            TestScene.Place(other, TestScene.OpenGround + Vector3.forward * 6f, heading: 180f);
            body.linearVelocity = Vector3.forward * 20f;
            other.GetComponent<Rigidbody>().linearVelocity = Vector3.back * 20f;
            TestScene.Simulate(0.4f, (vehicle, default), (other, default));
        }

        void CrashIntoBlock(float speed)
        {
            var block = GameObject.Find("Block of Test") ?? Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Concrete Block.prefab"));
            block.name = "Block of Test";
            TestScene.Place(block.transform, new Vector3(TestScene.OpenGround.x, block.transform.position.y, TestScene.OpenGround.z), heading: 0f);
            TestScene.Place(vehicle, TestScene.OpenGround + Vector3.back * 5f, heading: 0f);
            body.linearVelocity = Vector3.forward * speed;
            TestScene.Simulate(5f / speed, (vehicle, default));
        }

        /// <summary>Counts from the Crash that has just happened.</summary>
        float SecondsUntilSeated(VehicleInput input, System.Action eachStep)
        {
            Assert.That(ejection.State.IsDriverOut, Is.True, "was ejected");
            for (var step = 0; step < 600; step++)
            {
                if (!ejection.State.IsDriverOut) return ejection.State.SecondsSinceCrash;
                eachStep();
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
            }
            Assert.Fail("never sits again");
            return 0f;
        }

        static float Flat(Vector3 from, Vector3 to) => Vector3.ProjectOnPlane(to - from, Vector3.up).magnitude;
    }
}
