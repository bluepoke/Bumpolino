using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            // Every flight is a little different otherwise.
            Random.InitState(1);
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
        public void Each_has_caused_the_Crash_of_the_other_and_no_Bump_as_well()
        {
            var causes = NoteCauses();
            CrashHeadOn();
            Assert.That(causes, Is.EquivalentTo(new[] { ("Crash", vehicle, other), ("Crash", other, vehicle) }));
        }

        [Test]
        public void Nobody_has_caused_a_Crash_into_an_Obstacle()
        {
            var causes = NoteCauses();
            CrashIntoBlock(speed: 20f);
            Assert.That(causes, Is.EqualTo(new[] { ("Crash", vehicle, (Vehicle)null) }));
        }

        [Test]
        public void Nobody_has_caused_a_Crash_from_which_a_shield_protects()
        {
            var causes = NoteCauses();
            CrashHeadOn(isShielded: true);
            Assert.That(ejection.State.IsDriverOut, Is.False);
            Assert.That(causes, Is.EqualTo(new[] { ("Crash", other, vehicle) }), "only the one without a shield was hit");
        }

        [Test]
        public void A_PC_that_follows_the_Host_decides_nothing_about_causes()
        {
            var causes = NoteCauses();
            foreach (var each in new[] { vehicle, other })
            {
                each.GetComponent<BumpCounter>().Accept(0);
                each.GetComponent<Ejection>().Accept(default, default, 0f);
            }
            CrashHeadOn();
            Assert.That(causes, Is.Empty);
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
            Assert.That(seconds, Is.InRange(3.7f, 4.8f));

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
            var ahead = 0f;
            while (ejection.State.Phase == EjectionPhase.Flying)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, default), (other, default));
                yield return null;
                if (ejection.State.SecondsSinceCrash > EjectionRules.SecondsInAir) continue;
                Assert.That(driver.position.z, Is.GreaterThan(before - 0.01f), "never turns round");
                before = driver.position.z;
                ahead = driver.position.z - body.position.z;
            }
            Assert.That(ahead, Is.GreaterThan(1f), "hits the ground in front of it");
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
            TestScene.Simulate(2.2f, (vehicle, default));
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
            TestScene.Simulate(2.5f, (vehicle, default));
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

        [UnityTest]
        public IEnumerator The_Driver_flies_limply_bounces_and_comes_to_rest_where_they_get_up()
        {
            CrashIntoBlock(speed: 22f);
            var driver = vehicle.transform.Find("Look/Driver");
            var limbs = new[] { "Head", "Arm", "Right Arm", "Left Leg", "Right Leg" }.Select(name => driver.Find(name)).ToArray();
            var widest = new float[limbs.Length];
            var before = Quaternion.identity;
            var turned = 0f;
            var heights = new List<float>();
            yield return null;
            var place = driver.position;
            while (ejection.State.Phase == EjectionPhase.Flying)
            {
                yield return Step();
                for (var i = 0; i < limbs.Length; i++) widest[i] = Mathf.Max(widest[i], Quaternion.Angle(limbs[i].localRotation, Quaternion.identity));
                turned += Quaternion.Angle(before, driver.rotation);
                before = driver.rotation;
                heights.Add(driver.position.y);
                AssertSmooth();
            }
            Assert.That(widest.Min(), Is.GreaterThan(20f), "all limbs swing");
            Assert.That(widest[0], Is.LessThan(60f), "keeps their neck");
            Assert.That(turned, Is.GreaterThan(270f), "tumbles");
            Assert.That(heights.Max(), Is.GreaterThan(2.5f));
            Assert.That(Bounces(heights), Is.GreaterThanOrEqualTo(1));
            Assert.That(heights.Last(), Is.LessThan(0.7f), "lies on the ground");
            Assert.That(Flat(driver.position, ejection.DriverPlace), Is.LessThan(0.8f));

            while (ejection.State.Phase == EjectionPhase.GettingUp)
            {
                yield return Step();
                AssertSmooth();
            }
            Assert.That(Vector3.Angle(driver.up, Vector3.up), Is.LessThan(1f), "stands");

            void AssertSmooth()
            {
                Assert.That(Vector3.Distance(driver.position, place), Is.LessThan(0.7f), $"jumps after {ejection.State.SecondsSinceCrash} s");
                Assert.That(driver.position.y, Is.GreaterThan(0.1f), "in the ground");
                place = driver.position;
            }
        }

        [UnityTest]
        public IEnumerator A_harder_Crash_looks_more_violent()
        {
            var highest = new List<float>();
            foreach (var speed in new[] { 15f, 34f })
            {
                TestScene.Place(vehicle, TestScene.OpenGround, heading: 0f);
                Assert.That(ejection.TryBegin(new Impact(speed, 0f, 1f)), Is.True);
                var driver = vehicle.transform.Find("Look/Driver");
                highest.Add(0f);
                while (ejection.State.Phase == EjectionPhase.Flying)
                {
                    yield return Step();
                    highest[^1] = Mathf.Max(highest[^1], driver.position.y);
                }
                SecondsUntilSeated(default, () => { });
                TestScene.Simulate(3.1f, (vehicle, default));
                yield return null;
            }
            Assert.That(highest[1], Is.GreaterThan(highest[0] + 0.5f));
        }

        [UnityTest]
        public IEnumerator A_Vehicle_that_drives_into_a_Driver_on_the_ground_hurls_them_up_and_is_not_slowed_down()
        {
            CrashIntoBlock(speed: 20f);
            while (ejection.State.SecondsInPhase < 1.2f) yield return Step();
            var driver = vehicle.transform.Find("Look/Driver");
            var otherBody = other.GetComponent<Rigidbody>();
            TestScene.Place(other, new Vector3(driver.position.x - 5f, TestScene.RideHeight, driver.position.z), heading: 90f);
            otherBody.linearVelocity = Vector3.right * 20f;
            var highest = 0f;
            var place = driver.position;
            while (ejection.State.SecondsSinceCrash < 2.6f)
            {
                yield return Step((other, FullThrottle));
                highest = Mathf.Max(highest, driver.position.y);
                Assert.That(Vector3.Distance(driver.position, place), Is.LessThan(0.7f), "jumps");
                place = driver.position;
            }
            Assert.That(highest, Is.GreaterThan(1.2f));
            Assert.That(other.ForwardSpeed, Is.GreaterThan(18f));
            Assert.That(Flat(driver.position, ejection.DriverPlace), Is.LessThan(1.5f), "still gets up at the same place");
        }

        [UnityTest]
        public IEnumerator A_Driver_who_is_hit_right_before_getting_up_comes_down_again_smoothly()
        {
            CrashIntoBlock(speed: 20f);
            var driver = vehicle.transform.Find("Look/Driver");
            while (ejection.State.SecondsInPhase < 1.45f) yield return Step();
            TestScene.Place(other, new Vector3(driver.position.x - 4f, TestScene.RideHeight, driver.position.z), heading: 90f);
            other.GetComponent<Rigidbody>().linearVelocity = Vector3.right * 20f;
            var speed = 0f;
            var place = driver.position;
            while (ejection.State.Phase <= EjectionPhase.GettingUp)
            {
                yield return Step((other, FullThrottle));
                var speedNow = (driver.position.y - place.y) / TestScene.DeltaTime;
                if (ejection.State.SecondsSinceCrash > EjectionRules.SecondsOfFlying - 0.02f)
                    Assert.That(Mathf.Abs(speedNow - speed), Is.LessThan(3f), $"stops in the air after {ejection.State.SecondsSinceCrash} s");
                (speed, place) = (speedNow, driver.position);
            }
            Assert.That(Flat(driver.position, ejection.DriverPlace), Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator A_Driver_bounces_off_what_is_in_the_way_and_still_gets_up_at_the_right_place([Values(16f, 32f)] float jolt)
        {
            TestScene.Place(vehicle, TestScene.OpenGround, heading: 0f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube).AddComponent<Rigidbody>();
            wall.isKinematic = true;
            wall.transform.localScale = new Vector3(8f, 14f, 0.5f);
            wall.transform.position = TestScene.OpenGround + Vector3.forward * 4f;
            Physics.SyncTransforms();
            Assert.That(ejection.TryBegin(new Impact(jolt, 0f, 1f)), Is.True);
            var driver = vehicle.transform.Find("Look/Driver");
            var farthest = 0f;
            while (ejection.State.Phase == EjectionPhase.Flying)
            {
                ejection.Step(TestScene.DeltaTime);
                yield return null;
                if (ejection.State.SecondsSinceCrash < 1.3f) farthest = Mathf.Max(farthest, driver.position.z - TestScene.OpenGround.z);
            }
            Assert.That(farthest, Is.InRange(2f, 3.9f));
            Assert.That(ejection.DriverPlace.z, Is.GreaterThan(wall.position.z), "beyond the wall");
            Assert.That(Flat(driver.position, ejection.DriverPlace), Is.LessThan(0.8f));
        }

        [UnityTest]
        public IEnumerator The_Driver_of_a_giant_Vehicle_shrinks_with_it_and_lies_on_the_ground()
        {
            TestScene.Place(vehicle, TestScene.OpenGround, heading: 0f);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.Accept(new PowerUpState { SecondsLeftOfGiant = 0.3f });
            TestScene.Simulate(0.1f, (vehicle, default));
            Assert.That(vehicle.Size, Is.GreaterThan(1.2f));
            Assert.That(ejection.TryBegin(new Impact(20f, 0f, 1f)), Is.True);
            while (ejection.State.Phase == EjectionPhase.Flying) yield return Step();
            var driver = vehicle.transform.Find("Look/Driver");
            Assert.That(vehicle.Size, Is.EqualTo(1f));
            Assert.That(driver.position.y, Is.InRange(0.15f, 0.42f), "neither hovers nor sinks in");
        }

        [UnityTest]
        public IEnumerator A_Reset_in_flight_puts_the_Driver_back_whole()
        {
            CrashIntoBlock(speed: 20f);
            for (var i = 0; i < 40; i++) yield return Step();
            vehicle.PlaceAt(TestScene.OpenGround + Vector3.right * 6f, Quaternion.identity);
            yield return null;
            var driver = vehicle.transform.Find("Look/Driver");
            Assert.That(driver.localPosition, Is.EqualTo(vehicle.Model.DriverPlace));
            Assert.That(driver.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(driver.Find("Head").localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(driver.Find("Arm").localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(driver.Find("Left Leg").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Correcting_a_prediction_does_not_start_the_flight_again()
        {
            CrashIntoBlock(speed: 20f);
            var driver = vehicle.transform.Find("Look/Driver");
            for (var i = 0; i < 40; i++) yield return Step();
            var place = driver.position;
            for (var i = 0; i < 10; i++)
            {
                var state = ejection.State;
                state.SecondsInPhase -= 0.1f;
                state.SecondsSinceCrash -= 0.1f;
                ejection.Accept(state, ejection.DriverPlace, ejection.DriverFacing);
                yield return null;
                // One of its own steps at most.
                Assert.That(Vector3.Distance(driver.position, place), Is.LessThan(0.1f));
                ejection.Step(0.1f);
                yield return null;
                Assert.That(Vector3.Distance(driver.position, place), Is.LessThan(0.2f));
            }
        }

        /// <summary>Simulates a step at once. Yield it to have it shown too.</summary>
        object Step(params (Vehicle, VehicleInput)[] others)
        {
            TestScene.Simulate(TestScene.DeltaTime, others.Prepend((vehicle, default)).ToArray());
            return null;
        }

        /// <summary>How often it rises again.</summary>
        static int Bounces(List<float> heights)
        {
            var bounces = 0;
            var lowest = float.PositiveInfinity;
            var hasRisen = true;
            for (var i = 1; i < heights.Count; i++)
            {
                if (heights[i] < heights[i - 1])
                {
                    if (hasRisen) lowest = heights[i];
                    hasRisen = false;
                    lowest = Mathf.Min(lowest, heights[i]);
                }
                else if (!hasRisen && heights[i] > lowest + 0.15f)
                {
                    bounces++;
                    hasRisen = true;
                }
            }
            return bounces;
        }

        /// <summary>Fills up with who is hit from now on and who caused it.</summary>
        List<(string kind, Vehicle hit, Vehicle cause)> NoteCauses()
        {
            var causes = new List<(string, Vehicle, Vehicle)>();
            foreach (var each in new[] { vehicle, other })
            {
                var bumps = each.GetComponent<BumpCounter>();
                bumps.Bumped += cause => causes.Add(("Bump", each, cause));
                bumps.Crashed += cause => causes.Add(("Crash", each, cause));
            }
            return causes;
        }

        void CrashHeadOn(bool isShielded = false)
        {
            if (isShielded) vehicle.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 3f });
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
