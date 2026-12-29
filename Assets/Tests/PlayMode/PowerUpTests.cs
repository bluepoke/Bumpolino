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
    /// <summary>Collects and uses Power-Ups in the test area, faster than real time.</summary>
    public class PowerUpTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };
        static readonly VehicleInput UsePowerUp = new VehicleInput { Throttle = 1f, UsePowerUp = true };

        Vehicle vehicle;
        Vehicle other;
        Rigidbody body;
        Rigidbody otherBody;
        PowerUps powerUps;

        [UnitySetUp]
        public IEnumerator LoadTestAreaWithTwoVehicles()
        {
            yield return TestScene.Load();
            vehicle = TestScene.FindVehicle();
            other = Object.Instantiate(vehicle);
            body = vehicle.GetComponent<Rigidbody>();
            otherBody = other.GetComponent<Rigidbody>();
            powerUps = vehicle.GetComponent<PowerUps>();
            Start(vehicle, Vector3.zero);
            Start(other, new Vector3(18f, 0f, 10f));
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Driving_through_a_crate_collects_it_until_it_is_back()
        {
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            Meet(crate, vehicle);
            Assert.That(powerUps.State.Carried, Is.Not.EqualTo(PowerUp.None));
            Assert.That(crate.IsThere, Is.False);

            Meet(crate, other);
            Assert.That(other.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.None), "is empty for the next one");
            Start(other, new Vector3(18f, 0f, 10f));
            crate.Step(10f);
            Meet(crate, other);
            Assert.That(other.GetComponent<PowerUps>().State.Carried, Is.Not.EqualTo(PowerUp.None), "is back");
        }

        [Test]
        public void Who_carries_one_leaves_the_crate_to_others()
        {
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            powerUps.TryCollect(PowerUp.Shield);
            Meet(crate, vehicle);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.Shield));
            Assert.That(crate.IsThere, Is.True);
        }

        [Test]
        public void A_Vehicle_without_a_Driver_leaves_the_crate_to_others()
        {
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            vehicle.GetComponent<Ejection>().TryBegin(new Impact(20f, 20f));
            Meet(crate, vehicle);
            Assert.That(crate.IsThere, Is.True);
        }

        [Test]
        public void The_turbo_is_a_burst_of_speed()
        {
            body.linearVelocity = Vector3.forward * vehicle.Stats.topSpeed;
            Use(PowerUp.Turbo);
            TestScene.Simulate(0.8f, (vehicle, FullThrottle));
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(vehicle.Stats.topSpeed * 1.2f));

            Start(vehicle, Vector3.zero);
            powerUps.Step(false, true, 5f);
            body.linearVelocity = Vector3.forward * vehicle.Stats.topSpeed;
            TestScene.Simulate(0.5f, (vehicle, FullThrottle));
            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(vehicle.Stats.topSpeed).Within(0.5f), "is over");
        }

        [Test]
        public void Whoever_drives_into_an_oil_slick_loses_control_for_a_moment()
        {
            var (dry, _) = DriveBehind(leavesOil: false);
            var (slipped, slick) = DriveBehind(leavesOil: true);
            Assert.That(dry, Is.LessThan(0.3f), "straight on");
            Assert.That(slipped, Is.GreaterThan(1f), "swerves");
            Assert.That(powerUps.State.IsSlipping, Is.False, "not the one who left it");

            slick.Step(20f);
            Assert.That(slick.SecondsLeft, Is.Zero, "dries up");
        }

        [UnityTest]
        public IEnumerator An_oil_slick_is_gone_after_a_while()
        {
            Use(PowerUp.OilSlick);
            Object.FindAnyObjectByType<OilSlick>().Step(20f);
            yield return null;
            Assert.That(Object.FindObjectsByType<OilSlick>(), Is.Empty);
            Assert.That(OilSlick.IsAt(TestScene.OpenGround), Is.False);
        }

        [Test]
        public void A_shield_protects_from_oil_Bumps_and_Crashes()
        {
            Use(PowerUp.Shield);
            powerUps.Slip();
            Assert.That(powerUps.State.IsSlipping, Is.False);

            var pushed = RamFromBehind(speed: 12f, out var bumps);
            Assert.That(bumps, Is.Zero);
            Assert.That(pushed, Is.LessThan(2.5f), "hardly pushed");

            powerUps.Step(false, true, 20f);
            var pushedWithout = RamFromBehind(speed: 12f, out bumps);
            Assert.That(bumps, Is.EqualTo(1), "without it");
            Assert.That(pushedWithout, Is.GreaterThan(pushed * 2f), "without it");
        }

        [Test]
        public void Only_the_Driver_without_a_shield_is_ejected_in_a_Crash()
        {
            Use(PowerUp.Shield);
            Start(vehicle, Vector3.back * 6f);
            Start(other, Vector3.forward * 6f, heading: 180f);
            body.linearVelocity = Vector3.forward * 20f;
            otherBody.linearVelocity = Vector3.back * 20f;
            TestScene.Simulate(0.4f, (vehicle, default), (other, default));
            Assert.That(vehicle.IsDriverless, Is.False);
            Assert.That(other.IsDriverless, Is.True);
        }

        [Test]
        public void A_giant_car_is_larger_and_Bumps_harder()
        {
            var usual = MetresPushedByVehicle(PowerUp.None);
            var pushed = MetresPushedByVehicle(PowerUp.GiantCar);
            Assert.That(pushed, Is.GreaterThan(usual * 1.3f));
            Assert.That(Width(vehicle), Is.GreaterThan(Width(other) * 1.4f));
            Assert.That(vehicle.IsGrounded, Is.True);
            Assert.That(vehicle.IsOverturned, Is.False);

            TestScene.Simulate(8f, (vehicle, default), (other, default));
            Assert.That(Width(vehicle), Is.EqualTo(Width(other)).Within(0.05f), "is over");
            Assert.That(body.position.y, Is.EqualTo(otherBody.position.y).Within(0.05f), "stands as usual again");
        }

        [Test]
        public void A_giant_car_has_its_usual_size_after_a_Reset()
        {
            Use(PowerUp.GiantCar);
            TestScene.Simulate(1f, (vehicle, default));
            vehicle.PlaceAt(TestScene.OpenGround, Quaternion.identity);
            Physics.SyncTransforms();
            Assert.That(Width(vehicle), Is.EqualTo(Width(other)).Within(0.05f));
        }

        [Test]
        public void The_jump_spring_hops_over_another_Vehicle()
        {
            Start(vehicle, Vector3.back * 12f);
            Start(other, Vector3.zero);
            body.linearVelocity = Vector3.forward * vehicle.Stats.topSpeed;
            TestScene.Simulate(0.1f, (vehicle, FullThrottle), (other, default));
            Use(PowerUp.JumpSpring);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None));
            TestScene.Simulate(1.6f, (vehicle, FullThrottle), (other, default));
            Assert.That(body.position.z, Is.GreaterThan(otherBody.position.z + 5f), "is behind it");
            Assert.That(vehicle.IsGrounded && !vehicle.IsOverturned, Is.True, "lands on its wheels");
            Assert.That(Vector3.Distance(otherBody.position, TestScene.OpenGround), Is.LessThan(0.5f), "was not touched");
        }

        [Test]
        public void The_jump_spring_is_kept_in_the_air()
        {
            Start(vehicle, Vector3.up * 5f);
            Use(PowerUp.JumpSpring);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.JumpSpring));
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
        }

        [Test]
        public void The_boxing_glove_pushes_the_Vehicle_ahead_off_its_line()
        {
            var (aside, bumps) = PunchAhead(isShielded: false);
            Assert.That(aside, Is.InRange(2.5f, 9f));
            Assert.That(bumps, Is.EqualTo(1), "swears");
            Assert.That(vehicle.GetComponent<BumpCounter>().BumpsTaken, Is.Zero);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None), "is used");
        }

        [Test]
        public void Whoever_uses_the_boxing_glove_has_caused_the_Bump()
        {
            var causes = NoteCausesOfBumpingOther();
            PunchAhead(isShielded: false);
            Assert.That(causes, Is.EqualTo(new[] { vehicle }));
        }

        [Test]
        public void A_shield_protects_from_the_boxing_glove()
        {
            var causes = NoteCausesOfBumpingOther();
            var (aside, bumps) = PunchAhead(isShielded: true);
            Assert.That(aside, Is.LessThan(0.3f));
            Assert.That(bumps, Is.Zero);
            Assert.That(causes, Is.Empty);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None), "is used all the same");
        }

        [Test]
        public void The_boxing_glove_does_not_reach_through_a_wall()
        {
            Start(other, Vector3.forward * 9f);
            var wall = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Pit Wall.prefab");
            Object.Instantiate(wall, new Vector3(TestScene.OpenGround.x, 0f, TestScene.OpenGround.z + 5f), Quaternion.Euler(0f, 90f, 0f));
            Physics.SyncTransforms();
            Use(PowerUp.BoxingGlove);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.BoxingGlove));
        }

        [Test]
        public void A_giant_car_that_the_Host_takes_back_drives_as_usual_again()
        {
            Use(PowerUp.GiantCar);
            TestScene.Simulate(1f, (vehicle, default));
            // The network game corrects the size itself.
            powerUps.Accept(default);
            vehicle.transform.localScale = Vector3.one;
            TestScene.Simulate(TestScene.DeltaTime, (vehicle, default), (other, default));
            Assert.That(body.centerOfMass, Is.EqualTo(otherBody.centerOfMass));
        }

        [TestCase(-8f, false, TestName = "The_boxing_glove_is_kept_while_nobody_is_in_front")]
        [TestCase(40f, false, TestName = "The_boxing_glove_is_kept_while_the_next_one_is_out_of_reach")]
        [TestCase(8f, true, TestName = "The_boxing_glove_spares_whoever_has_no_Driver")]
        public void The_boxing_glove_is_kept(float metresAhead, bool isDriverless)
        {
            Start(other, Vector3.forward * metresAhead);
            if (isDriverless) other.GetComponent<Ejection>().TryBegin(new Impact(20f, 20f));
            Use(PowerUp.BoxingGlove);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.BoxingGlove));
            Assert.That(powerUps.State.SecondsLeftOfPunch, Is.Zero);
        }

        [Test]
        public void Nothing_can_be_used_before_the_start_or_without_a_Driver()
        {
            vehicle.IsHeld = true;
            Use(PowerUp.Turbo);
            Assert.That(powerUps.State.HasTurbo, Is.False, "before the start");

            vehicle.IsHeld = false;
            TestScene.Simulate(TestScene.DeltaTime, (vehicle, default));
            vehicle.GetComponent<Ejection>().TryBegin(new Impact(20f, 20f));
            TestScene.Simulate(0.1f, (vehicle, UsePowerUp));
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.Turbo), "without a Driver");
        }

        /// <summary>m by which the other one leaves its way behind the Vehicle, and the last oil slick.</summary>
        (float swerve, OilSlick slick) DriveBehind(bool leavesOil)
        {
            Start(vehicle, Vector3.zero);
            if (leavesOil) Use(PowerUp.OilSlick);
            Start(vehicle, new Vector3(18f, 0f, 10f));
            Start(other, Vector3.back * 14f);
            otherBody.linearVelocity = Vector3.forward * 20f;
            var swerve = 0f;
            for (var i = 0; i < 75; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, default), (other, FullThrottle));
                swerve = Mathf.Max(swerve, Mathf.Abs(otherBody.position.x - TestScene.OpenGround.x));
            }
            return (swerve, Object.FindObjectsByType<OilSlick>().LastOrDefault());
        }

        /// <returns>m by which the Vehicle was pushed.</returns>
        float RamFromBehind(float speed, out int bumps)
        {
            Start(vehicle, Vector3.zero);
            Start(other, Vector3.back * 6f);
            var before = vehicle.GetComponent<BumpCounter>().BumpsTaken;
            otherBody.linearVelocity = Vector3.forward * speed;
            TestScene.Simulate(1f, (vehicle, default), (other, default));
            bumps = vehicle.GetComponent<BumpCounter>().BumpsTaken - before;
            return body.position.z - TestScene.OpenGround.z;
        }

        /// <returns>m by which the other one was pushed.</returns>
        float MetresPushedByVehicle(PowerUp used)
        {
            Start(other, Vector3.zero);
            Start(vehicle, Vector3.back * 14f);
            if (used != PowerUp.None) Use(used);
            TestScene.Simulate(1f, (vehicle, default), (other, default));
            Start(vehicle, Vector3.back * 6f);
            body.linearVelocity = Vector3.forward * 12f;
            TestScene.Simulate(1f, (vehicle, default), (other, default));
            return otherBody.position.z - TestScene.OpenGround.z;
        }

        /// <summary>Fills up with who Bumps the other one from now on.</summary>
        List<Vehicle> NoteCausesOfBumpingOther()
        {
            var causes = new List<Vehicle>();
            other.GetComponent<BumpCounter>().Bumped += causes.Add;
            return causes;
        }

        (float metresAside, int bumps) PunchAhead(bool isShielded)
        {
            Start(vehicle, Vector3.back * 8f);
            Start(other, Vector3.zero);
            if (isShielded)
            {
                other.GetComponent<PowerUps>().TryCollect(PowerUp.Shield);
                TestScene.Simulate(TestScene.DeltaTime, (other, UsePowerUp));
            }
            body.linearVelocity = otherBody.linearVelocity = Vector3.forward * 15f;
            powerUps.TryCollect(PowerUp.BoxingGlove);
            TestScene.Simulate(TestScene.DeltaTime, (vehicle, UsePowerUp), (other, FullThrottle));
            TestScene.Simulate(1f, (vehicle, default), (other, FullThrottle));
            return (Mathf.Abs(otherBody.position.x - TestScene.OpenGround.x), other.GetComponent<BumpCounter>().BumpsTaken);
        }

        static float Width(Vehicle vehicle) => vehicle.GetComponents<Collider>().Max(part => part.bounds.size.x);

        void Use(PowerUp kind)
        {
            powerUps.TryCollect(kind);
            TestScene.Simulate(TestScene.DeltaTime, (vehicle, UsePowerUp));
        }

        static void Meet(PowerUpCrate crate, Vehicle visitor)
        {
            TestScene.Place(visitor, crate.transform.position + Vector3.down * 0.3f, heading: 0f);
            crate.Step(TestScene.DeltaTime);
        }

        static void Start(Vehicle vehicle, Vector3 beside, float heading = 0f) => TestScene.Place(vehicle, TestScene.OpenGround + beside, heading);
    }
}
