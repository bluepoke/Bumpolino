using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Drives through the puddles of the race circuit and beside them.</summary>
    public class PuddleTests
    {
        Track track;
        Vehicle vehicle;
        Rigidbody body;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            vehicle = TestScene.Join();
            body = vehicle.GetComponent<Rigidbody>();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Slows_a_Vehicle_down_a_little()
        {
            var puddle = track.Puddles[0];
            var wet = SpeedAfterCrossing(puddle.beside);
            var dry = SpeedAfterCrossing(-puddle.beside);

            TestContext.WriteLine($"{wet:F1} m/s instead of {dry:F1} m/s");
            Assert.That(wet / dry, Is.InRange(0.7f, 0.92f));
        }

        [Test]
        public void Lets_a_Vehicle_slide()
        {
            var puddle = track.Puddles[0];
            var wet = SlideAt(puddle.beside);
            var dry = SlideAt(-puddle.beside);

            TestContext.WriteLine($"{wet:F2} m instead of {dry:F2} m");
            Assert.That(wet, Is.GreaterThan(1.6f * dry));
        }

        [Test]
        public void Leaves_room_to_drive_past_every_one()
        {
            foreach (var puddle in track.Puddles)
            {
                var room = track.RoadWidth / 2f + Mathf.Abs(puddle.beside) - puddle.width / 2f;
                Assert.That(room, Is.GreaterThan(2.5f), $"at {puddle.metres} m");
            }
        }

        [Test]
        public void Is_where_it_is_shown()
        {
            var surface = Object.FindAnyObjectByType<RoadSurface>();
            var mesh = surface.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var water = mesh.GetTriangles(4).Distinct().Select(i => surface.transform.TransformPoint(vertices[i])).ToArray();
            Assert.That(track.Puddles.Count, Is.GreaterThan(1));
            foreach (var puddle in track.Puddles)
            {
                var middle = track.PoseAt(puddle.metres, puddle.beside).position;
                var shown = water.Where(place => Vector3.Distance(place, middle) < puddle.length).ToArray();
                Assert.That(shown, Is.Not.Empty, $"at {puddle.metres} m");
                foreach (var place in shown)
                {
                    Assert.That(track.IsInPuddle(Vector3.Lerp(middle, place, 0.97f)), $"dry inside at {place}");
                    Assert.That(track.IsBesideRoad(place), Is.False, $"reaches beyond the road at {place}");
                }
                var edge = shown.OrderByDescending(place => Vector3.Distance(place, middle)).First();
                Assert.That(track.IsInPuddle(Vector3.LerpUnclamped(middle, edge, 1.05f)), Is.False, "wet outside");
            }
        }

        float SpeedAfterCrossing(float beside)
        {
            var puddle = track.Puddles[0];
            var start = track.PoseAt(puddle.metres - puddle.length / 2f - 3f, beside);
            Place(start, start.rotation * Vector3.forward * 22f);
            var forward = start.rotation * Vector3.forward;
            while (Vector3.Dot(body.position - start.position, forward) < puddle.length + 3f)
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));
            return vehicle.ForwardSpeed;
        }

        /// <summary>m that it moves sideways after a push.</summary>
        float SlideAt(float beside)
        {
            var start = track.PoseAt(track.Puddles[0].metres, beside);
            var right = start.rotation * Vector3.right;
            Place(start, right * 5f);
            TestScene.Simulate(0.4f, (vehicle, default));
            return Vector3.Dot(body.position - start.position, right);
        }

        void Place(Pose pose, Vector3 velocity)
        {
            TestScene.Place(vehicle, pose.position + Vector3.up * 0.72f, pose.rotation.eulerAngles.y);
            body.linearVelocity = velocity;
        }
    }
}
