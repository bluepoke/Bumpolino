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
            PutWall(5f);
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
        public void The_magnet_pulls_its_user_up_to_the_next_one_and_lets_go_before_they_touch()
        {
            var touched = false;
            other.GetComponent<BumpCounter>().HitSomething += hit => touched |= hit.Other == body;
            Start(vehicle, Vector3.back * 20f);
            Start(other, Vector3.zero);
            Use(PowerUp.Magnet);
            Assert.That(powerUps.State.HasMagnet, Is.True);
            var fastest = 0f;
            var seconds = 0f;
            for (; powerUps.State.HasMagnet; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(3.1f));
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, default), (other, default));
                fastest = Mathf.Max(fastest, vehicle.ForwardSpeed);
            }
            Assert.That(fastest, Is.GreaterThan(8f), "m/s without any throttle");
            Assert.That(seconds, Is.LessThan(2.9f), "lets go when it gets there");
            Assert.That(otherBody.position.z - body.position.z, Is.InRange(4f, 7f), "m apart");
            TestScene.Simulate(1f, (vehicle, default), (other, default));
            Assert.That(touched, Is.False);
            Assert.That(Vector3.Distance(otherBody.position, TestScene.OpenGround), Is.LessThan(0.1f), "does nothing to the one in front");
        }

        [Test]
        public void The_magnet_catches_up_with_somebody_just_as_fast()
        {
            var (gapWithout, _) = Chase(PowerUp.None);
            var (gap, speedOfOther) = Chase(PowerUp.Magnet);
            Assert.That(gapWithout, Is.EqualTo(18f).Within(1f));
            Assert.That(gap, Is.LessThan(12f));
            Assert.That(speedOfOther, Is.EqualTo(other.Stats.topSpeed).Within(0.5f), "is not held back");
            Assert.That(other.GetComponent<BumpCounter>().BumpsTaken, Is.Zero);

            (float gap, float speedOfOther) Chase(PowerUp used)
            {
                Start(vehicle, Vector3.back * 18f);
                Start(other, Vector3.zero);
                body.linearVelocity = otherBody.linearVelocity = Vector3.forward * vehicle.Stats.topSpeed;
                if (used != PowerUp.None) powerUps.TryCollect(used);
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, UsePowerUp), (other, FullThrottle));
                TestScene.Simulate(1f, (vehicle, FullThrottle), (other, FullThrottle));
                return (otherBody.position.z - body.position.z, other.ForwardSpeed);
            }
        }

        [TestCase(-10f, false, TestName = "The_magnet_is_kept_while_nobody_is_in_front")]
        [TestCase(5f, false, TestName = "The_magnet_is_kept_while_the_next_one_is_right_in_front")]
        [TestCase(12f, true, TestName = "The_magnet_is_kept_while_a_wall_is_in_between")]
        public void The_magnet_is_kept(float metresAhead, bool isBehindWall)
        {
            Start(other, Vector3.forward * metresAhead);
            if (isBehindWall) PutWall(6f);
            Use(PowerUp.Magnet);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.Magnet));
            Assert.That(powerUps.State.HasMagnet, Is.False);
        }

        [Test]
        public void The_magnet_also_pulls_towards_a_shielded_one()
        {
            Start(vehicle, Vector3.back * 15f);
            Start(other, Vector3.zero);
            other.GetComponent<PowerUps>().TryCollect(PowerUp.Shield);
            TestScene.Simulate(TestScene.DeltaTime, (other, UsePowerUp));
            Use(PowerUp.Magnet);
            TestScene.Simulate(0.5f, (vehicle, default), (other, default));
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(5f));
        }

        [Test]
        public void The_scare_horn_pushes_everybody_around_away_without_a_Bump([Values(0f, 90f, 180f, 270f)] float direction, [Values] bool isHeardByFirst)
        {
            // The one of the two that takes its step first must not matter.
            var (user, scared) = isHeardByFirst ? (other, vehicle) : (vehicle, other);
            var way = Quaternion.Euler(0f, direction, 0f) * Vector3.forward;
            Start(user, Vector3.zero);
            Start(scared, way * 6f);
            var causes = new List<Vehicle>();
            foreach (var each in new[] { vehicle, other }) each.GetComponent<BumpCounter>().Bumped += causes.Add;
            Sound(user);
            Assert.That(Vector3.Dot(scared.transform.position - TestScene.OpenGround, way), Is.InRange(8f, 14f), "m from the user");
            Assert.That(Vector3.Distance(user.transform.position, TestScene.OpenGround), Is.LessThan(0.3f), "stays");
            Assert.That(causes, Is.Empty);
        }

        [Test]
        public void The_scare_horn_takes_the_foot_off_the_accelerator()
        {
            var (_, unscared) = DriveAlong(PowerUp.None);
            var (isScared, speed) = DriveAlong(PowerUp.ScareHorn);
            Assert.That(isScared, Is.True);
            Assert.That(speed, Is.LessThan(unscared - 4f), "m/s after half a second at full throttle");
        }

        [TestCase(11f, false, TestName = "The_scare_horn_is_too_far_away")]
        [TestCase(6f, true, TestName = "A_shield_protects_from_the_scare_horn")]
        public void The_scare_horn_does_nothing_to(float metres, bool isShielded)
        {
            Start(other, Vector3.right * metres);
            if (isShielded) other.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 5f });
            Sound(vehicle);
            Assert.That(Vector3.Distance(otherBody.position, TestScene.OpenGround + Vector3.right * metres), Is.LessThan(0.1f));
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None), "is used all the same");
        }

        [Test]
        public void The_scare_horn_can_be_used_alone()
        {
            Start(other, Vector3.right * 20f);
            Use(PowerUp.ScareHorn);
            Assert.That(powerUps.State.SecondsLeftOfHorn, Is.GreaterThan(0f));
        }

        [Test]
        public void Bees_make_the_Vehicle_steer_restlessly_until_the_scare_horn_chases_them_away()
        {
            var calm = MetresOfSwerving(default);
            var restless = MetresOfSwerving(new PowerUpState { SecondsLeftOfBees = PowerUpRules.SecondsOfBees });
            Assert.That(calm, Is.LessThan(0.1f));
            Assert.That(restless, Is.InRange(0.8f, 4f), "clear to see, but it can still be driven");

            Start(vehicle, Vector3.zero);
            powerUps.Accept(new PowerUpState { SecondsLeftOfBees = 3f, Carried = PowerUp.ScareHorn });
            TestScene.Simulate(TestScene.DeltaTime, (vehicle, UsePowerUp));
            Assert.That(powerUps.State.HasBees, Is.False);

            float MetresOfSwerving(PowerUpState state)
            {
                Start(vehicle, Vector3.back * 20f);
                powerUps.Accept(state);
                body.linearVelocity = Vector3.forward * 20f;
                var (left, right) = (0f, 0f);
                for (var i = 0; i < 120; i++)
                {
                    TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = 0.5f }));
                    left = Mathf.Min(left, body.position.x - TestScene.OpenGround.x);
                    right = Mathf.Max(right, body.position.x - TestScene.OpenGround.x);
                }
                return right - left;
            }
        }

        [Test]
        public void Repeating_steps_from_the_same_state_gives_the_same([Values(PowerUp.Magnet, PowerUp.ScareHorn)] PowerUp kind, [Values(0, 1, 2)] int stepsBefore)
        {
            Start(vehicle, Vector3.zero);
            Start(other, Vector3.forward * 7.5f);
            powerUps.TryCollect(kind);
            TestScene.Simulate(TestScene.DeltaTime * stepsBefore, (vehicle, UsePowerUp), (other, FullThrottle));
            var others = other.GetComponent<PowerUps>();
            var before = (Pose(body), body.linearVelocity, Pose(otherBody), otherBody.linearVelocity, powerUps.State, others.State);
            TestScene.Simulate(0.4f, (vehicle, UsePowerUp), (other, FullThrottle));
            var expected = (body.position, otherBody.position, others.State);

            foreach (var (thing, pose, velocity) in new[] { (body, before.Item1, before.Item2), (otherBody, before.Item3, before.Item4) })
            {
                TestScene.Place(thing, pose.position, 0f);
                thing.rotation = thing.transform.rotation = pose.rotation;
                thing.linearVelocity = velocity;
            }
            Physics.SyncTransforms();
            powerUps.Accept(before.Item5);
            others.Accept(before.Item6);
            TestScene.Simulate(0.4f, (vehicle, UsePowerUp), (other, FullThrottle));
            Assert.That(Vector3.Distance(body.position, expected.Item1), Is.LessThan(0.05f));
            Assert.That(Vector3.Distance(otherBody.position, expected.Item2), Is.LessThan(0.05f));
            Assert.That(others.State.SecondsLeftOfScare, Is.EqualTo(expected.State.SecondsLeftOfScare).Within(0.001f));

            static Pose Pose(Rigidbody thing) => new Pose(thing.position, thing.rotation);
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

        /// <summary>Right across, in front of the open ground.</summary>
        static void PutWall(float metresAhead)
        {
            var wall = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Pit Wall.prefab");
            Object.Instantiate(wall, new Vector3(TestScene.OpenGround.x, 0f, TestScene.OpenGround.z + metresAhead), Quaternion.Euler(0f, 90f, 0f));
            Physics.SyncTransforms();
        }

        /// <summary>Uses the scare horn while nobody drives, and waits for a second.</summary>
        void Sound(Vehicle user)
        {
            user.GetComponent<PowerUps>().TryCollect(PowerUp.ScareHorn);
            var press = new VehicleInput { UsePowerUp = true };
            TestScene.Simulate(1f, (vehicle, user == vehicle ? press : default), (other, user == other ? press : default));
        }

        /// <returns>Whether the other one, who goes at full throttle beside the user, was scared, and how fast it is half a second later.</returns>
        (bool isScared, float speed) DriveAlong(PowerUp used)
        {
            Start(vehicle, Vector3.back * 10f);
            Start(other, new Vector3(5f, 0f, -10f));
            body.linearVelocity = otherBody.linearVelocity = Vector3.forward * 12f;
            if (used != PowerUp.None) powerUps.TryCollect(used);
            TestScene.Simulate(TestScene.DeltaTime * 2f, (vehicle, UsePowerUp), (other, FullThrottle));
            var isScared = other.GetComponent<PowerUps>().State.IsScared;
            TestScene.Simulate(0.45f, (vehicle, default), (other, FullThrottle));
            return (isScared, other.ForwardSpeed);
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
