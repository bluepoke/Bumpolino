using System.Collections;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Drives the Vehicle of the test area with scripted inputs, faster than real time.</summary>
    public class DrivingTests
    {
        const float DeltaTime = 1f / 60f;

        Vehicle vehicle;
        Rigidbody body;
        VehicleStats stats;
        VehicleStats shippedStats;
        Vector3 startForward;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            yield return SceneManager.LoadSceneAsync("TestArea");
            Physics.simulationMode = SimulationMode.Script;
            vehicle = Object.FindAnyObjectByType<Vehicle>();
            body = vehicle.GetComponent<Rigidbody>();
            foreach (var controls in vehicle.GetComponents<PlayerControls>()) controls.enabled = false;
            shippedStats = vehicle.Stats;
            stats = ScriptableObject.CreateInstance<VehicleStats>();
            vehicle.Stats = stats;
        }

        [TearDown]
        public void RestorePhysics() => Physics.simulationMode = SimulationMode.FixedUpdate;

        [Test]
        public void Accelerates_to_its_top_speed_but_not_beyond()
        {
            stats.topSpeed = 15f;
            PlaceOnOpenGround();

            var fastest = 0f;
            Drive(throttle: 1f, steer: 0f, seconds: 3f, eachStep: () => fastest = Mathf.Max(fastest, vehicle.ForwardSpeed));

            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(15f).Within(1f));
            Assert.That(fastest, Is.LessThan(15.5f));
        }

        [Test]
        public void Better_acceleration_covers_more_ground()
        {
            stats.acceleration = 6f;
            var sluggish = MetresAfterOneSecond();
            stats.acceleration = 18f;
            var quick = MetresAfterOneSecond();

            Assert.That(quick, Is.GreaterThan(sluggish * 2f));
        }

        float MetresAfterOneSecond()
        {
            PlaceOnOpenGround();
            var start = body.position;
            Drive(throttle: 1f, steer: 0f, seconds: 1f);
            return Vector3.Distance(start, body.position);
        }

        [Test]
        public void Is_stopped_by_the_fixed_Obstacle_and_can_reverse_away()
        {
            var rock = GameObject.Find("Rock").transform.position;
            Place(rock + Vector3.left * 14f, Quaternion.Euler(0f, 90f, 0f));
            Drive(throttle: 1f, steer: 0f, seconds: 2.5f);
            Assert.That(body.position.x, Is.LessThan(rock.x), "did not pass through");

            var stoppedAt = body.position;
            Drive(throttle: -1f, steer: 0f, seconds: 2f);
            Assert.That(Vector3.Distance(stoppedAt, body.position), Is.GreaterThan(3f));
            Assert.That(Tilt(), Is.LessThan(5f));
        }

        [Test]
        public void Brakes_to_a_stop_within_its_own_acceleration_time_and_then_reverses_slowly()
        {
            PlaceOnOpenGround();
            Drive(throttle: 1f, steer: 0f, seconds: 1f);
            var secondsToStop = 0f;
            while (vehicle.ForwardSpeed > 0f && secondsToStop < 5f)
            {
                Drive(throttle: -1f, steer: 0f, seconds: DeltaTime);
                secondsToStop += DeltaTime;
            }
            Drive(throttle: -1f, steer: 0f, seconds: 2f);

            Assert.That(secondsToStop, Is.LessThan(1f));
            Assert.That(vehicle.ForwardSpeed, Is.InRange(-stats.topSpeed / 2f, -2f));
        }

        [Test]
        public void Rolls_to_a_stop_when_the_Player_lets_go()
        {
            PlaceOnOpenGround();
            Drive(throttle: 1f, steer: 0f, seconds: 1f);
            Drive(throttle: 0f, steer: 0f, seconds: 5f);

            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(0f).Within(0.1f));
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void Turns_towards_the_side_it_is_steered_to(float steer)
        {
            PlaceInTheMiddle();
            Drive(throttle: 0.5f, steer: steer, seconds: 1f);

            Assert.That(HeadingChange() * steer, Is.InRange(30f, 170f));
        }

        [Test]
        public void Swings_its_nose_to_the_opposite_side_when_reversing()
        {
            PlaceInTheMiddle();
            Drive(throttle: -1f, steer: 1f, seconds: 0.8f);

            Assert.That(HeadingChange(), Is.LessThan(-15f));
        }

        [Test]
        public void Does_not_turn_on_the_spot()
        {
            PlaceInTheMiddle();
            Drive(throttle: 0f, steer: 1f, seconds: 1f);

            Assert.That(HeadingChange(), Is.EqualTo(0f).Within(2f));
        }

        [Test]
        public void Low_grip_makes_it_drift_further_out_of_a_corner()
        {
            stats.grip = shippedStats.grip;
            var sharpest = LargestDriftAngleInACorner();
            stats.grip = 10f;
            var slippery = LargestDriftAngleInACorner();

            TestContext.WriteLine($"drift {sharpest:F1} with shipped grip, {slippery:F1} with grip 10");
            Assert.That(sharpest, Is.InRange(20f, 35f), "clear drift even with good grip");
            Assert.That(slippery, Is.GreaterThan(sharpest + 5f));
            Assert.That(slippery, Is.LessThan(75f), "never spins out");
        }

        [Test]
        public void Drifting_does_not_make_it_faster_than_its_top_speed()
        {
            stats.grip = 10f;
            stats.topSpeed = 12f;
            PlaceInTheMiddle();
            var fastest = 0f;
            Drive(throttle: 1f, steer: 1f, seconds: 4f, eachStep: () => fastest = Mathf.Max(fastest, body.linearVelocity.magnitude));

            Assert.That(fastest, Is.LessThan(12.5f));
        }

        [Test]
        public void Shipped_Vehicle_is_quick_and_corners_tightly()
        {
            vehicle.Stats = shippedStats;
            PlaceOnOpenGround();
            Drive(throttle: 1f, steer: 0f, seconds: 2f);
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(24f));

            PlaceInTheMiddle();
            Drive(throttle: 1f, steer: 0f, seconds: 0.6f);
            Drive(throttle: 1f, steer: 1f, seconds: 1f);
            Assert.That(HeadingChange(), Is.GreaterThan(130f).Or.LessThan(0f), "more than half a turn within a second");
        }

        [Test]
        public void Handbrake_makes_the_tail_step_out_further_in_a_corner([Values(0.6f, 1.1f)] float secondsOfRunUp)
        {
            vehicle.Stats = shippedStats;
            var normal = LargestDriftAngleInACorner(steer: 0.6f, secondsOfRunUp: secondsOfRunUp);
            var withHandbrake = LargestDriftAngleInACorner(steer: 0.6f, handbrake: true, secondsOfRunUp: secondsOfRunUp);

            TestContext.WriteLine($"drift {normal:F1}, with handbrake {withHandbrake:F1}");
            Assert.That(withHandbrake, Is.InRange(normal + 8f, 75f));
        }

        [Test]
        public void Handbrake_stops_the_Vehicle_in_a_straight_line_without_reversing()
        {
            PlaceOnOpenGround();
            Drive(throttle: 1f, steer: 0f, seconds: 1f);
            var before = vehicle.ForwardSpeed;
            Drive(throttle: 1f, steer: 0f, seconds: 0.4f, handbrake: true);
            Assert.That(vehicle.ForwardSpeed, Is.LessThan(before - 3f), "slows down even at full throttle");

            Drive(throttle: -1f, steer: 0f, seconds: 3f, handbrake: true);
            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(0f).Within(0.1f));
            Assert.That(HeadingChange(), Is.EqualTo(0f).Within(3f));
        }

        [Test]
        public void Regains_its_grip_after_the_handbrake_is_released()
        {
            LargestDriftAngleInACorner(steer: 0.6f, handbrake: true);
            Assume.That(DriftAngle(), Is.GreaterThan(5f));
            Drive(throttle: 1f, steer: 0f, seconds: 0.8f);

            Assert.That(DriftAngle(), Is.LessThan(3f));
        }

        [Test]
        public void Recovers_from_a_drift_when_the_steering_is_released()
        {
            LargestDriftAngleInACorner();
            Assume.That(DriftAngle(), Is.GreaterThan(5f));
            Drive(throttle: 1f, steer: 0f, seconds: 0.6f);

            Assert.That(DriftAngle(), Is.LessThan(3f));
        }

        [Test]
        public void Heavy_Vehicles_turn_in_more_slowly()
        {
            stats.weight = 700f;
            var light = HeadingChangeAfterTurningIn();
            stats.weight = 2000f;
            var heavy = HeadingChangeAfterTurningIn();

            Assert.That(heavy, Is.LessThan(light * 0.8f));
        }

        [Test]
        public void Jumps_the_ramp_and_lands_stably([Values(0f, 1.5f)] float metresOffCentre)
        {
            vehicle.Stats = shippedStats;
            PlaceBeforeRamp(metresOffCentre);

            var airborneSeconds = 0f;
            var highest = 0f;
            var steepestTilt = 0f;
            Drive(throttle: 1f, steer: 0f, seconds: 2.8f, eachStep: () =>
            {
                if (!vehicle.IsGrounded) airborneSeconds += DeltaTime;
                highest = Mathf.Max(highest, body.position.y);
                steepestTilt = Mathf.Max(steepestTilt, Tilt());
            });

            TestContext.WriteLine($"airborne {airborneSeconds:F2} s, highest {highest:F2} m, tilt {steepestTilt:F0}, x {body.position.x:F1}");
            Assert.That(airborneSeconds, Is.GreaterThan(0.4f));
            Assert.That(highest, Is.GreaterThan(2.5f));
            Assert.That(steepestTilt, Is.LessThan(35f));
            Assert.That(vehicle.IsGrounded, Is.True);
            Assert.That(Tilt(), Is.LessThan(5f));
            Assert.That(Mathf.Abs(HeadingChange()), Is.LessThan(10f), "keeps its direction");
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(shippedStats.topSpeed * 0.7f), "keeps its momentum");
        }

        [Test]
        public void Lands_on_its_wheels_after_catching_the_ramp_with_one_side_only([Values(-3.6f, 3.6f)] float metresOffCentre)
        {
            vehicle.Stats = shippedStats;
            PlaceBeforeRamp(metresOffCentre);
            var steepestTilt = 0f;
            Drive(throttle: 1f, steer: 0f, seconds: 2.8f, eachStep: () =>
                steepestTilt = Mathf.Max(steepestTilt, Tilt()));

            TestContext.WriteLine($"tilt {steepestTilt:F0}, heading {HeadingChange():F0}");
            Assert.That(vehicle.IsGrounded, Is.True);
            Assert.That(Tilt(), Is.LessThan(5f));
        }

        [Test]
        public void Levels_out_in_the_air()
        {
            PlaceInTheMiddle();
            body.position += Vector3.up * 7f;
            body.rotation *= Quaternion.Euler(50f, 0f, 60f);
            Drive(throttle: 0f, steer: 0f, seconds: 0.6f);

            Assert.That(body.position.y, Is.GreaterThan(2f), "still in the air");
            Assert.That(Tilt(), Is.LessThan(20f));
        }

        float HeadingChangeAfterTurningIn()
        {
            PlaceInTheMiddle();
            Drive(throttle: 1f, steer: 0f, seconds: 0.8f);
            Drive(throttle: 1f, steer: 1f, seconds: 0.25f);
            return HeadingChange();
        }

        float LargestDriftAngleInACorner(float steer = 1f, bool handbrake = false, float secondsOfRunUp = 0.7f)
        {
            PlaceInTheMiddle();
            Drive(throttle: 1f, steer: 0f, seconds: secondsOfRunUp);
            var largest = 0f;
            Drive(throttle: 1f, steer: steer, seconds: 0.5f, eachStep: () => largest = Mathf.Max(largest, DriftAngle()), handbrake: handbrake);
            return largest;
        }

        float Tilt() => Vector3.Angle(vehicle.transform.up, Vector3.up);

        float DriftAngle() => Vector3.Angle(vehicle.transform.forward, body.linearVelocity);

        float HeadingChange() => Vector3.SignedAngle(startForward, vehicle.transform.forward, Vector3.up);

        void PlaceInTheMiddle() => Place(GameObject.Find("Open Middle").transform);

        /// <summary>The lane along the edge of the test area is free of Obstacles for its whole length.</summary>
        void PlaceOnOpenGround() => Place(GameObject.Find("Open Lane").transform);

        void PlaceBeforeRamp(float metresOffCentre)
        {
            var ramp = GameObject.Find("Ramp").transform;
            Place(ramp.position - ramp.forward * 22f + ramp.right * metresOffCentre, ramp.rotation);
        }

        void Place(Transform spot) => Place(spot.position, spot.rotation);

        void Place(Vector3 position, Quaternion rotation)
        {
            body.position = position + Vector3.up;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            Drive(0f, 0f, 1f);
            startForward = vehicle.transform.forward;
        }

        void Drive(float throttle, float steer, float seconds, System.Action eachStep = null, bool handbrake = false)
        {
            var steps = Mathf.RoundToInt(seconds / DeltaTime);
            for (var i = 0; i < steps; i++)
            {
                vehicle.Step(new VehicleInput { Throttle = throttle, Steer = steer, Handbrake = handbrake }, DeltaTime);
                Physics.Simulate(DeltaTime);
                eachStep?.Invoke();
            }
        }
    }
}
