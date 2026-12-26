using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What the Players on one PC see of the race circuit.</summary>
    public class SharedZoomTests
    {
        const float NearLimit = 44f;

        Track track;
        Race race;
        Camera view;
        SharedZoom zoom;

        float ShareOfFullTrackView => view.transform.position.y / zoom.FullTrackView.position.y;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            view = Camera.main;
            view.aspect = 16f / 9f;
            zoom = view.GetComponent<SharedZoom>();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void The_whole_Track_fits_into_the_Full_Track_View([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            view.aspect = screenShape;
            var all = zoom.FullTrackView;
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
        public void Shows_the_whole_Track_until_somebody_joins()
        {
            view.transform.position = Vector3.zero;
            zoom.Follow(TestScene.DeltaTime);
            Assert.That(Vector3.Distance(view.transform.position, zoom.FullTrackView.position), Is.LessThan(0.1f));
        }

        [Test]
        public void Follows_all_Players_and_shows_each_the_road_of_the_next_two_seconds([Values(1, 2, 4)] int count)
        {
            // The fastest starts in front, so that nobody has to overtake.
            var autopilots = Enumerable.Range(0, count).Select(i => new Autopilot(TestScene.Join(), track.RacingLine, pace: 1f - 0.2f * i)).ToList();
            var vehicles = Object.FindAnyObjectByType<Controls.LocalPlayers>().Vehicles;
            var ahead = new List<float>();
            var closeness = new List<float>();
            var speed = new List<float>();
            var turning = new List<float>();
            zoom.Follow(TestScene.DeltaTime);
            TestScene.StartRace(race);

            var end = autopilots[0].Nearest + track.CentreLine.Count * 1.2f;
            for (var step = 0; autopilots[0].Nearest < end; step++)
            {
                Assert.That(step, Is.LessThan(60 * 60), "stuck");
                TestScene.Simulate(TestScene.DeltaTime, autopilots.Select((autopilot, i) => (vehicles[i], autopilot.Input())).ToArray());
                race.Step(TestScene.DeltaTime);

                var before = view.transform.position;
                var facing = view.transform.rotation;
                zoom.Follow(TestScene.DeltaTime);
                speed.Add(Vector3.Distance(view.transform.position, before) / TestScene.DeltaTime);
                turning.Add(Quaternion.Angle(facing, view.transform.rotation) / TestScene.DeltaTime);
                closeness.Add(ShareOfFullTrackView);
                for (var i = 0; i < count; i++)
                {
                    Assert.That(IsSeen(vehicles[i]), $"loses sight of Player {i} at {vehicles[i].transform.position}");
                    var metres = Mathf.Max(20, Mathf.RoundToInt(2f * vehicles[i].ForwardSpeed));
                    ahead.Add(Enumerable.Range(autopilots[i].Nearest, metres).Count(point => IsSeen(track.CentreLine[point % track.CentreLine.Count])) / (float)metres);
                }
            }

            TestContext.WriteLine($"sees {ahead.Average():P0} of the next two seconds, at worst {ahead.Min():P0}; distance {closeness.Min():P0} to {closeness.Max():P0} of the Full Track View, {closeness.Average():P0} on average; camera up to {speed.Max():F0} m/s and {turning.Max():F0} degrees/s");
            Assert.That(ahead.Average(), Is.GreaterThan(0.9f));
            Assert.That(ahead.Min(), Is.GreaterThan(0.9f));
            Assert.That(closeness.Max(), Is.LessThan(1.001f), "no further than the Full Track View");
            Assert.That(speed.Max(), Is.LessThan(75f), "moves smoothly, although it swings around the Players");
            Assert.That(turning.Max(), Is.LessThan(45f), "turns gently");
            if (count == 1) Assert.That(closeness.Average(), Is.LessThan(0.4f), "closer than the Full Track View");
        }

        [Test]
        public void Moves_in_when_the_Players_are_close_together_and_out_when_they_are_apart()
        {
            var first = TestScene.Join();
            TestScene.Join();
            zoom.Follow(TestScene.DeltaTime);
            var together = ShareOfFullTrackView;

            TestScene.Place(first, track.CentreLine[track.CentreLine.Count / 2] + Vector3.up * 0.75f, heading: 0f);
            for (var i = 0; i < 240; i++) zoom.Follow(TestScene.DeltaTime);
            Assert.That(together, Is.LessThan(ShareOfFullTrackView * 0.85f));
        }

        [Test]
        public void Never_gets_closer_than_the_near_limit()
        {
            var vehicles = new[] { TestScene.Join(), TestScene.Join() };
            for (var point = 0; point < track.CentreLine.Count; point += 10)
            {
                foreach (var vehicle in vehicles) TestScene.Place(vehicle, track.CentreLine[point] + Vector3.up * 0.75f, heading: 0f);
                for (var i = 0; i < 120; i++) zoom.Follow(TestScene.DeltaTime);
                Assert.That(vehicles.Min(vehicle => view.WorldToViewportPoint(vehicle.transform.position).z), Is.GreaterThan(NearLimit - 0.5f));
            }
        }

        [Test]
        public void Nobody_leaves_the_screen_even_when_jumping_to_a_corner_of_the_grass([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            view.aspect = screenShape;
            var corners = new[] { new Vector3(-84f, 0.75f, -47f), new Vector3(81f, 0.75f, -47f), new Vector3(81f, 0.75f, 50f), new Vector3(-84f, 0.75f, 50f) };
            var home = track.CentreLine[0] + Vector3.up * 0.75f;
            var vehicles = corners.Select(_ => TestScene.Join()).ToArray();

            for (var away = 1; away < 1 << corners.Length; away++)
            {
                foreach (var vehicle in vehicles) TestScene.Place(vehicle, home, heading: 90f);
                for (var i = 0; i < 180; i++) zoom.Follow(TestScene.DeltaTime);

                for (var i = 0; i < corners.Length; i++)
                    if ((away & 1 << i) != 0) TestScene.Place(vehicles[i], corners[i], heading: 90f);
                for (var frame = 0; frame < 120; frame++)
                {
                    zoom.Follow(TestScene.DeltaTime);
                    foreach (var vehicle in vehicles) Assert.That(IsSeen(vehicle), $"{vehicle.transform.position} in frame {frame}");
                }
            }
        }

        /// <summary>All of its bodywork, not only its middle.</summary>
        bool IsSeen(Vehicle vehicle) => vehicle.GetComponents<BoxCollider>().All(box => Enumerable.Range(0, 8).All(corner => IsSeen(
            vehicle.transform.TransformPoint(box.center + Vector3.Scale(box.size / 2f, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1))))));

        bool IsSeen(Vector3 place)
        {
            var point = view.WorldToViewportPoint(place);
            return Mathf.Min(point.x, point.y) > 0f && Mathf.Max(point.x, point.y) < 1f;
        }
    }
}
