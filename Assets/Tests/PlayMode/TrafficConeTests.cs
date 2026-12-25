using System.Collections;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Puts a single traffic cone on the empty race circuit.</summary>
    public class TrafficConeTests
    {
        Rigidbody cone;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Traffic Cone.prefab");
            cone = Object.Instantiate(prefab, Object.FindAnyObjectByType<Track>().CentreLine[30], Quaternion.identity).GetComponent<Rigidbody>();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Stands_still_until_somebody_hits_it()
        {
            var before = cone.position;
            TestScene.Simulate(3f);

            Assert.That(Vector3.Distance(cone.position, before), Is.LessThan(0.05f));
            Assert.That(Vector3.Angle(cone.rotation * Vector3.up, Vector3.up), Is.LessThan(1f));
            Assert.That(cone.IsSleeping(), "costs nothing while it stands there");
        }

        [Test]
        public void Nobody_can_look_through_it_from_any_side()
        {
            // Like the camera, a ray only notices the outside of a surface.
            var shape = new GameObject("Shape").AddComponent<MeshCollider>();
            shape.sharedMesh = cone.GetComponent<MeshFilter>().sharedMesh;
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
        public void Is_pushed_away_when_hit_hardly_slows_the_Vehicle_down_and_stays_where_it_lands()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            var forward = vehicle.transform.forward;
            var place = vehicle.transform.position + forward * 7f;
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
            Assert.That(Vector3.Distance(landed, place), Is.GreaterThan(0.7f), "pushed away");
            // Depending on how it falls, the Vehicle takes it along or drives over it.
            Assert.That(Mathf.Min(fromVehicle, Vector3.Distance(landed, place)), Is.LessThan(10f), "not flung across the Track");
            Assert.That(slowest, Is.GreaterThan(0.85f));
            Assert.That(vehicle.IsOverturned, Is.False);
            Assert.That(Vector3.Distance(cone.position, landed), Is.LessThan(0.01f), "stays");
        }
    }
}
