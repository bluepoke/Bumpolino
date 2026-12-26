using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The desert Track with its big jumps and the tumbleweeds.</summary>
    public class DesertTests
    {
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
        public void A_Vehicle_flies_far_over_every_jump_and_lands_on_its_wheels([Values(0, 1, 2, 3)] int number, [Values("Mini", "Buggy", "Pickup", "Sports Car")] string model)
        {
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
            var vehicle = TestScene.Join();
            vehicle.Model = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset");
            TestScene.StartRace(race);
            var jump = track.Jumps[number];
            var from = Mathf.RoundToInt(jump.stretch.from) - 12;
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.Place(vehicle, track.CentreLine[from] + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(from)).eulerAngles.y);
            body.linearVelocity = track.ForwardAt(from) * vehicle.Stats.topSpeed;
            var autopilot = new Autopilot(vehicle, track.CentreLine);
            var (tilt, tookOff, landed) = (0f, 0, 0);
            for (var step = 0; autopilot.Nearest < jump.stretch.to + 12f; step++)
            {
                Assert.That(step, Is.LessThan(10 * 60), $"stuck at {body.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
                race.Step(TestScene.DeltaTime);
                tilt = Mathf.Max(tilt, Vector3.Angle(body.rotation * Vector3.up, Vector3.up));
                if (vehicle.IsGrounded && landed <= tookOff) tookOff = landed = autopilot.Nearest;
                else if (!vehicle.IsGrounded) landed = autopilot.Nearest;
            }
            TestContext.WriteLine($"leans up to {tilt:F0} degrees");
            Assert.That(tilt, Is.LessThan(40f));
            Assert.That(vehicle.IsDriverless, Is.False);
            Assert.That(track.IsBesideRoad(body.position), Is.False);
            Assert.That(landed - tookOff, Is.GreaterThan(12), "m in the air");
        }

        [Test]
        public void Whoever_comes_slowly_gets_over_a_jump_too()
        {
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var from = Mathf.RoundToInt(track.Jumps[0].stretch.from) - 3;
            TestScene.Place(vehicle, track.CentreLine[from] + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(from)).eulerAngles.y);
            var autopilot = new Autopilot(vehicle, track.CentreLine, 0.3f);
            for (var step = 0; autopilot.Nearest < track.Jumps[0].stretch.to; step++)
            {
                Assert.That(step, Is.LessThan(20 * 60), $"stuck at {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
            }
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
