using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Grandstands, buildings and trucks around the race circuit, and what stands around the other Tracks.</summary>
    [TestFixture("RaceCircuit"), TestFixture("City"), TestFixture("Desert"), TestFixture("Beach"), TestFixture("Mountains"), TestFixture("Forest"), TestFixture("PirateHarbour")]
    public class SceneryTests
    {
        readonly string scene;
        Track track;
        Transform scenery;

        public SceneryTests(string scene) => this.scene = scene;

        [UnitySetUp]
        public IEnumerator LoadTrack()
        {
            yield return TestScene.Load(scene, withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            scenery = GameObject.Find("Scenery").transform;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Never_hides_the_road([Values(-35f, 0f, 35f)] float aside)
        {
            // As flat as the camera ever looks.
            var towardsCamera = Quaternion.Euler(42f, aside, 0f) * Vector3.back;
            for (var point = 0; point < track.CentreLine.Count; point++)
                for (var side = -1; side <= 1; side++)
                {
                    var place = track.PointBeside(point, side * track.RoadWidth / 2f) + Vector3.up * 0.1f;
                    foreach (var hit in Physics.RaycastAll(place, towardsCamera, 80f))
                        Assert.That(hit.transform.IsChildOf(scenery), Is.False, $"{hit.transform.name} at {hit.transform.position} hides {point} m");
                }
        }

        [Test]
        public void Leaves_room_beside_the_road()
        {
            var solids = scenery.GetComponentsInChildren<Collider>();
            Assert.That(solids.Length, Is.GreaterThan(30));
            foreach (var solid in solids)
            {
                var room = track.CentreLine.Min(place => Vector3.Distance(solid.ClosestPoint(place), place)) - track.RoadWidth / 2f;
                Assert.That(room, Is.GreaterThan(3f), $"{solid.name} at {solid.transform.position}");
            }
        }

        [Test]
        public void Stands_on_the_ground()
        {
            foreach (Transform part in scenery)
            {
                var ground = Ground.At(part.position);
                Assert.That(ground.HasValue, Is.True, part.name);
                Assert.That(part.position.y - ground.Value.point.y, Is.InRange(-0.2f, 4.5f), $"{part.name} at {part.position}");
            }
        }

        [Test]
        public void Nobody_drives_through_a_grandstand()
        {
            if (scene != "RaceCircuit") Assert.Ignore("has none");
            var vehicle = TestScene.Join();
            var stand = scenery.Cast<Transform>().First(part => part.name.StartsWith("Grandstand"));
            var start = stand.position + stand.forward * 3.4f - stand.right * 20f;
            start = Ground.At(start).Value.point + Vector3.up * 0.75f;
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            // From some way off towards the end of it.
            TestScene.Place(vehicle, start, Quaternion.LookRotation(stand.right).eulerAngles.y);
            TestScene.Simulate(3f, (vehicle, new VehicleInput { Throttle = 1f }));
            var place = Quaternion.Inverse(stand.rotation) * (vehicle.transform.position - stand.position);
            Assert.That(place.x, Is.InRange(-16f, -12f), "has got there, but no further");
            Assert.That(place.z, Is.GreaterThan(0f), "not past it either");
        }
    }
}
