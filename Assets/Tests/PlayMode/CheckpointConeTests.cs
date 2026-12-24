using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The traffic cones that show where the Checkpoints of the race circuit are.</summary>
    public class CheckpointConeTests
    {
        Track track;
        Rigidbody[] cones;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            cones = Object.FindObjectsByType<LooseObstacle>().Select(cone => cone.GetComponent<Rigidbody>()).ToArray();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void One_stands_at_each_end_of_every_Checkpoint_beside_the_road()
        {
            Assert.That(cones.Length, Is.EqualTo(2 * track.Checkpoints.Count));
            foreach (var checkpoint in track.Checkpoints)
            {
                var right = Vector3.Cross(Vector3.up, checkpoint.Forward);
                var across = cones.Select(cone => cone.position - checkpoint.Position)
                    .Where(offset => Mathf.Abs(Vector3.Dot(offset, checkpoint.Forward)) < 0.1f && offset.magnitude < track.RoadWidth)
                    .Select(offset => Vector3.Dot(offset, right)).OrderBy(metres => metres).ToArray();

                Assert.That(across.Length, Is.EqualTo(2), $"at {checkpoint.Position}");
                Assert.That(across[0], Is.InRange(-6f, -5f), "at the left edge");
                Assert.That(across[1], Is.InRange(5f, 6f), "at the right edge");
            }
            Assert.That(cones.All(cone => track.IsBesideRoad(cone.position)), "none on another part of the road");
        }

        [Test]
        public void They_stand_still_until_somebody_hits_them()
        {
            var before = cones.Select(cone => cone.position).ToArray();
            TestScene.Simulate(3f);

            for (var i = 0; i < cones.Length; i++)
            {
                Assert.That(Vector3.Distance(cones[i].position, before[i]), Is.LessThan(0.05f));
                Assert.That(Vector3.Angle(cones[i].rotation * Vector3.up, Vector3.up), Is.LessThan(1f));
                Assert.That(cones[i].IsSleeping(), "costs nothing while it stands there");
            }
        }

        [Test]
        public void Nobody_can_look_through_one_from_any_side()
        {
            // Like the camera, a ray only notices the outside of a surface.
            var shape = new GameObject("Shape").AddComponent<MeshCollider>();
            shape.sharedMesh = cones[0].GetComponent<MeshFilter>().sharedMesh;
            shape.transform.position = Vector3.up * 50f;
            Physics.SyncTransforms();
            var middle = shape.bounds.center;

            // Odd angles, because a ray that runs exactly along an edge between two faces can slip through.
            for (var turn = 2; turn < 360; turn += 5)
                for (var tilt = -88; tilt <= 88; tilt += 4)
                {
                    var direction = Quaternion.Euler(tilt, turn, 0f) * Vector3.forward;
                    Assert.That(shape.Raycast(new Ray(middle - direction * 5f, direction), out _, 10f), $"open when looking along {direction}");
                }
        }

        [Test]
        public void One_that_is_hit_is_pushed_away_hardly_slows_the_Vehicle_down_and_stays_where_it_lands()
        {
            var vehicle = TestScene.Join();
            var forward = vehicle.transform.forward;
            var cone = cones[0];
            var place = vehicle.transform.position + forward * 9f;
            TestScene.Place(cone, new Vector3(place.x, 0.05f, place.z), heading: 0f);

            var slowest = 1f;
            for (var i = 0; i < 60; i++)
            {
                var before = vehicle.ForwardSpeed;
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));
                if (before > 3f) slowest = Mathf.Min(slowest, vehicle.ForwardSpeed / before);
            }
            TestScene.Simulate(5f, (vehicle, new VehicleInput { Handbrake = true }));
            var landed = cone.position;
            TestScene.Simulate(3f, (vehicle, new VehicleInput { Handbrake = true }));

            var fromVehicle = Vector3.Distance(landed, vehicle.transform.position);
            TestContext.WriteLine($"pushed {Vector3.Distance(landed, place):F1} m, lies {fromVehicle:F1} m from the Vehicle, which keeps {slowest:P0} of its speed");
            Assert.That(Vector3.Distance(landed, place), Is.GreaterThan(3f), "pushed away");
            Assert.That(fromVehicle, Is.LessThan(10f), "not flung across the Track");
            Assert.That(slowest, Is.GreaterThan(0.85f));
            Assert.That(vehicle.IsOverturned, Is.False);
            Assert.That(Vector3.Distance(cone.position, landed), Is.LessThan(0.01f), "stays");
        }
    }
}
