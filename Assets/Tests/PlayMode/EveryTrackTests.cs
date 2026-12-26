using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What holds for every Track.</summary>
    [TestFixture("RaceCircuit"), TestFixture("City")]
    public class EveryTrackTests
    {
        const float RideHeight = 0.75f;
        const float VehicleWidth = 2.1f;

        readonly string scene;
        Track track;

        public EveryTrackTests(string scene) => this.scene = scene;

        [UnitySetUp]
        public IEnumerator LoadTrack()
        {
            yield return TestScene.Load(scene, withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void The_whole_Track_fits_into_the_Full_Track_View([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            var view = Camera.main;
            view.aspect = screenShape;
            var all = view.GetComponent<SharedZoom>().FullTrackView;
            view.transform.SetPositionAndRotation(all.position, all.rotation);

            var seen = track.CentreLine.SelectMany((point, i) => new[] { -1f, 1f }.Select(
                side => view.WorldToViewportPoint(track.PointBeside(i, side * track.RoadWidth / 2f)))).ToList();

            Assert.That(seen.All(point => point.z > view.nearClipPlane && point.z < view.farClipPlane));
            Assert.That(seen.Min(point => Mathf.Min(point.x, point.y)), Is.GreaterThan(0f));
            Assert.That(seen.Max(point => Mathf.Max(point.x, point.y)), Is.LessThan(1f));
            var used = Mathf.Max(seen.Max(point => point.x) - seen.Min(point => point.x), seen.Max(point => point.y) - seen.Min(point => point.y));
            Assert.That(used, Is.GreaterThan(0.8f), "no further away than needed");
        }

        [Test]
        public void A_Cup_can_end_here() => Assert.That(Object.FindAnyObjectByType<CupCeremony>(), Is.Not.Null, "its winner is celebrated on the last Track");

        [Test]
        public void The_ground_is_where_the_road_is_shown()
        {
            for (var i = 0; i < track.CentreLine.Count; i++)
                foreach (var share in new[] { -0.42f, -0.2f, 0f, 0.2f, 0.42f })
                {
                    var place = track.PointBeside(i, share * track.RoadWidth);
                    Assert.That(Ground.At(place + Vector3.up * RideHeight)?.point.y, Is.EqualTo(place.y).Within(0.15f), $"at point {i}, {share} of the road beside the middle");
                }
        }

        [Test]
        public void There_is_always_room_for_a_Vehicle_to_pass()
        {
            const float Step = 0.1f;
            var moving = Object.FindAnyObjectByType<MovingObstacle>();
            var width = moving.GetComponent<BoxCollider>().size.x;
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            moving.gameObject.SetActive(false);
            Physics.SyncTransforms();
            for (var i = 0; i < track.CentreLine.Count; i++)
            {
                var (widest, room) = (0f, 0f);
                for (var beside = -track.RoadWidth / 2f; beside <= track.RoadWidth / 2f; beside += Step)
                {
                    var pose = track.PoseAt(i, beside);
                    // The moving Obstacle can be beside any fixed one.
                    var isBlocked = Mathf.Abs(beside - moving.Beside) < width / 2f
                        || Physics.OverlapBox(pose.position + pose.up * RideHeight, new Vector3(Step / 2f, 0.3f, 2f), pose.rotation).Any(found => found.attachedRigidbody);
                    room = isBlocked ? 0f : room + Step;
                    widest = Mathf.Max(widest, room);
                }
                Assert.That(widest, Is.GreaterThan(VehicleWidth + 0.5f), $"{i} m after the start");
            }
        }
    }
}
