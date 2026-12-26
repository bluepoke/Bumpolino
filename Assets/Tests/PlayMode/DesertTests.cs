using System.Collections;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The desert Track with its big Jumps and the tumbleweeds.</summary>
    public class DesertTests
    {
        const float RideHeight = 0.75f;

        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadDesert()
        {
            yield return TestScene.Load("Desert", withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            GameObject.Find("Scenery").SetActive(false);
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void A_Vehicle_flies_far_over_every_Jump_and_lands_on_its_wheels([Values(0, 1, 2, 3)] int number, [Values("Mini", "Buggy", "Pickup", "Sports Car")] string model, [Values] bool hasTurbo)
        {
            var jump = track.Jumps[number];
            var vehicle = VehicleBefore(jump, 5f);
            vehicle.Model = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset");
            TestScene.StartRace(race);
            var body = vehicle.GetComponent<Rigidbody>();
            body.linearVelocity = vehicle.transform.forward * vehicle.Stats.topSpeed;
            if (hasTurbo) vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            var autopilot = new Autopilot(vehicle, track.CentreLine);
            var (tilt, tookOff, lastInAir) = (0f, 0, 0);
            for (var step = 0; autopilot.Nearest < jump.Lip + 10f || !vehicle.IsGrounded; step++)
            {
                Assert.That(step, Is.LessThan(10 * 60), $"stuck at {body.position}");
                var input = autopilot.Input();
                if (autopilot.Nearest < jump.Lip) input.Throttle = 1f;
                input.UsePowerUp = step == 0;
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
                race.Step(TestScene.DeltaTime);
                tilt = Mathf.Max(tilt, Vector3.Angle(body.rotation * Vector3.up, Vector3.up));
                if (vehicle.IsGrounded) tookOff = lastInAir == 0 ? autopilot.Nearest : tookOff;
                else lastInAir = autopilot.Nearest;
            }
            TestContext.WriteLine($"leans up to {tilt:F0} degrees, in the air from {tookOff} to {lastInAir} m");
            Assert.That(tilt, Is.LessThan(40f));
            Assert.That(vehicle.IsDriverless, Is.False);
            Assert.That(track.IsBesideRoad(body.position + Vector3.down * 0.5f), Is.False, $"at {body.position}");
            Assert.That(lastInAir - tookOff, Is.GreaterThan(8), "m in the air");
        }

        [Test]
        public void Whoever_comes_slowly_gets_over_a_Jump_too()
        {
            var jump = track.Jumps[0];
            var vehicle = VehicleBefore(jump, 3f);
            TestScene.StartRace(race);
            var autopilot = new Autopilot(vehicle, track.CentreLine, 0.3f);
            for (var step = 0; autopilot.Nearest < jump.stretch.to; step++)
            {
                Assert.That(step, Is.LessThan(20 * 60), $"stuck at {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
            }
        }

        [Test]
        public void Checkpoints_count_for_whoever_flies_over_them()
        {
            foreach (var checkpoint in track.Checkpoints)
                Assert.That(checkpoint.IsPassed(checkpoint.Position + checkpoint.Up * 5.5f - checkpoint.Forward, checkpoint.Position + checkpoint.Up * 5.5f + checkpoint.Forward, out _, out _), Is.True);
        }

        [Test]
        public void The_Power_Up_Crate_is_never_where_Vehicles_fly()
        {
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            for (var attempt = 0; attempt < 100; attempt++)
            {
                var other = Object.Instantiate(crate);
                other.Step(TestScene.DeltaTime);
                Assert.That(track.IsFlownOver(track.NearestPoint(other.transform.position)), Is.False);
                Object.DestroyImmediate(other.gameObject);
            }
        }

        /// <summary>One that has the road to itself.</summary>
        Vehicle VehicleBefore(Jump jump, float metres)
        {
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
            var vehicle = TestScene.Join();
            var from = Mathf.RoundToInt(jump.stretch.from - metres);
            TestScene.Place(vehicle, track.CentreLine[from] + Vector3.up * RideHeight, Quaternion.LookRotation(track.ForwardAt(from)).eulerAngles.y);
            return vehicle;
        }

        [UnityTest]
        public IEnumerator Tumbleweeds_roll_around_the_Track_from_one_side_of_the_road_to_the_other()
        {
            var weeds = Object.FindObjectsByType<MovingObstacle>();
            Assert.That(weeds.Length, Is.EqualTo(3));
            Assert.That(weeds.Select(weed => weed.StartsAt).Distinct().Count(), Is.EqualTo(3));
            var weed = weeds[0].GetComponent<Rigidbody>();
            var ball = weed.transform.Find("Ball");
            TestScene.Join();
            TestScene.WaitForGreen(race);
            var start = track.NearestPoint(weed.position);
            var (left, right) = (0f, 0f);
            for (var frame = 0; frame < 20 * 20; frame++)
            {
                var (place, turned) = (weed.position, ball.rotation);
                for (var step = 0; step < 3; step++)
                {
                    race.Step(TestScene.DeltaTime);
                    Physics.Simulate(TestScene.DeltaTime);
                }
                yield return null;
                var lane = track.LaneOf(weed.position, track.NearestPoint(weed.position));
                (left, right) = (Mathf.Min(left, lane), Mathf.Max(right, lane));
                if (frame > 0 && Vector3.Distance(place, weed.position) > 0.1f) Assert.That(Quaternion.Angle(turned, ball.rotation), Is.GreaterThan(3f), "rolls");
            }
            Assert.That((left, right), Is.EqualTo((-right, right)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) < 1f ? 0 : 1));
            Assert.That(right, Is.InRange(2f, track.RoadWidth / 2f - 1f));
            Assert.That(track.NearestPoint(weed.position) - start, Is.Not.InRange(-60, 60), "far along the road");
        }
    }
}
