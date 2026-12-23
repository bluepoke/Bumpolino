using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>Drives on the race circuit with scripted inputs, faster than real time.</summary>
    public class RaceTests
    {
        Track track;
        Race race;
        Vehicle vehicle;

        int Lap => race.Progress.LapOf(race.Configuration);

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.FindVehicle();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator A_Player_finishes_a_Race_over_five_laps_and_sees_that_it_is_over()
        {
            yield return null;
            Assert.That(Shown("lap"), Is.EqualTo("Lap 1 / 5"));
            Assert.That(Shown("message"), Is.Empty);

            var seconds = Drive(track.RacingLine, metres: 10f);
            for (var lap = 1; lap <= 5; lap++)
            {
                Assert.That(race.Progress.HasFinished, Is.False);
                Assert.That(Lap, Is.EqualTo(lap));
                seconds += Drive(track.RacingLine, metres: track.RacingLine.Count);
            }
            yield return null;

            TestContext.WriteLine($"{seconds:F0} s for five laps");
            Assert.That(race.Progress.HasFinished, Is.True);
            Assert.That(Shown("lap"), Is.EqualTo("Lap 5 / 5"));
            Assert.That(Shown("message"), Is.EqualTo("Finished!"));
        }

        [UnityTest]
        public IEnumerator A_shortcut_across_the_grass_does_not_count_and_the_Player_is_told()
        {
            var line = track.RacingLine;
            var shortcut = line.Take(line.Count / 6).Concat(line.Skip(line.Count / 2)).ToList();

            Drive(shortcut, metres: line.Count * 0.6f);
            yield return null;
            Assert.That(Shown("message"), Is.EqualTo("Go back, you missed a part!"));

            Drive(shortcut, metres: line.Count * 0.5f);
            Assert.That(Lap, Is.EqualTo(1));
        }

        [Test]
        public void Cutting_across_the_grass_between_any_two_places_misses_a_part()
        {
            var road = track.CentreLine;
            var body = vehicle.GetComponent<Rigidbody>();
            var counted = new List<string>();
            for (var leave = 5; leave < road.Count; leave += 5)
                for (var skipped = 20; skipped <= road.Count / 2; skipped += 5)
                {
                    var back = leave + skipped;
                    var saved = skipped - Vector3.Distance(road[leave], road[back % road.Count]);
                    if (saved < 8f || back >= road.Count) continue;

                    var attempt = Object.Instantiate(race);
                    Move(attempt, 0, leave);
                    for (var share = 0f; share < 1f; share += 0.02f) MoveTo(attempt, Vector3.Lerp(road[leave], road[back], share));
                    Move(attempt, back, road.Count + 2);
                    if (attempt.Progress.LapOf(attempt.Configuration) == 2) counted.Add($"{leave} to {back} saves {saved:F0} m");
                    Object.Destroy(attempt.gameObject);
                }
            Assert.That(counted, Is.Empty);

            void Move(Race attempt, int from, int to)
            {
                for (var i = from; i < to; i++) MoveTo(attempt, road[i % road.Count]);
            }

            void MoveTo(Race attempt, Vector3 position)
            {
                body.position = position;
                attempt.Step(TestScene.DeltaTime);
            }
        }

        [Test]
        public void Driving_the_wrong_way_round_does_not_count()
        {
            TestScene.Place(vehicle, vehicle.transform.position, heading: vehicle.transform.eulerAngles.y + 180f);

            Drive(track.RacingLine.Reverse().ToList(), metres: track.RacingLine.Count * 2.2f);

            Assert.That(Lap, Is.EqualTo(1));
            Assert.That(race.Progress.CheckpointsPassed, Is.Zero);
        }

        [Test]
        public void The_Racing_Line_stays_on_the_road()
        {
            foreach (var point in track.RacingLine)
                Assert.That(track.CentreLine.Min(centre => Vector3.Distance(centre, point)), Is.LessThan(track.RoadWidth / 2f - 1f));
        }

        [Test]
        public void The_whole_Track_fits_into_the_Full_Track_View([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            var camera = Camera.main;
            camera.aspect = screenShape;
            camera.transform.position = camera.GetComponent<SharedZoom>().FullTrackView;

            var seen = track.CentreLine.SelectMany((point, i) => new[] { -1f, 1f }.Select(
                side => camera.WorldToViewportPoint(track.PointBeside(i, side * track.RoadWidth / 2f)))).ToList();

            Assert.That(seen.All(point => point.z > camera.nearClipPlane && point.z < camera.farClipPlane));
            Assert.That(seen.Min(point => Mathf.Min(point.x, point.y)), Is.GreaterThan(0f));
            Assert.That(seen.Max(point => Mathf.Max(point.x, point.y)), Is.LessThan(1f));
            var used = Mathf.Max(seen.Max(point => point.x) - seen.Min(point => point.x), seen.Max(point => point.y) - seen.Min(point => point.y));
            Assert.That(used, Is.GreaterThan(0.8f), "no further away than needed");
        }

        [Test]
        public void The_Shared_Zoom_follows_the_Vehicle_and_shows_the_next_quarter_of_the_Track()
        {
            var camera = Camera.main;
            camera.aspect = 16f / 9f;
            var zoom = camera.GetComponent<SharedZoom>();
            var fullHeight = zoom.FullTrackView.y;
            var quarter = track.CentreLine.Count / 4;
            var ahead = new List<float>();
            var closeness = new List<float>();
            var speed = new List<float>();
            zoom.Follow(TestScene.DeltaTime);

            Drive(track.RacingLine, metres: track.CentreLine.Count * 1.2f, eachStep: nearest =>
            {
                var before = camera.transform.position;
                zoom.Follow(TestScene.DeltaTime);
                speed.Add(Vector3.Distance(camera.transform.position, before) / TestScene.DeltaTime);
                Assert.That(IsSeen(vehicle.transform.position, margin: 0.03f), $"loses sight of the Vehicle at {vehicle.transform.position}");
                ahead.Add(Enumerable.Range(nearest, quarter).Count(i => IsSeen(track.CentreLine[i % track.CentreLine.Count], margin: 0f)) / (float)quarter);
                closeness.Add(camera.transform.position.y / fullHeight);
            });

            TestContext.WriteLine($"sees {ahead.Average():P0} of the next quarter, at worst {ahead.Min():P0}; distance {closeness.Min():P0} to {closeness.Max():P0} of the Full Track View, {closeness.Average():P0} on average; camera up to {speed.Max():F0} m/s");
            Assert.That(ahead.Average(), Is.GreaterThan(0.9f));
            Assert.That(ahead.Min(), Is.GreaterThan(0.7f));
            Assert.That(closeness.Average(), Is.LessThan(0.75f), "closer than the Full Track View");
            Assert.That(closeness.Max(), Is.LessThan(1.001f));
            Assert.That(speed.Max(), Is.LessThan(60f), "moves smoothly");

            bool IsSeen(Vector3 place, float margin)
            {
                var point = camera.WorldToViewportPoint(place);
                return Mathf.Min(point.x, point.y) > margin && Mathf.Max(point.x, point.y) < 1f - margin;
            }
        }

        static string Shown(string label) =>
            Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q<Label>(label) is { resolvedStyle: { display: DisplayStyle.Flex } } shown ? shown.text : "";

        /// <summary>Steers towards a point ahead on a closed line and slows down for corners.</summary>
        /// <param name="eachStep">Gets the nearest point of the line.</param>
        /// <returns>How many seconds it took.</returns>
        float Drive(IReadOnlyList<Vector3> line, float metres, System.Action<int> eachStep = null)
        {
            var body = vehicle.GetComponent<Rigidbody>();
            var nearest = Enumerable.Range(0, line.Count).OrderBy(i => (line[i] - body.position).sqrMagnitude).First();
            var end = nearest + metres;
            var seconds = 0f;
            for (; nearest < end; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(metres / 5f), $"stuck at {body.position}");
                while ((At(nearest + 1) - body.position).sqrMagnitude < (At(nearest) - body.position).sqrMagnitude) nearest++;

                var angle = AngleTo(At(nearest + 5 + (int)(vehicle.ForwardSpeed * 0.2f)));
                var bend = Mathf.Abs(AngleTo(At(nearest + 8 + (int)(vehicle.ForwardSpeed * 0.7f))));
                var speed = Mathf.Lerp(24f, 11f, bend / 60f);
                vehicle.Step(new VehicleInput
                {
                    Steer = Mathf.Clamp(angle / 20f, -1f, 1f),
                    Throttle = Mathf.Clamp((speed - vehicle.ForwardSpeed) / 2f, -1f, 1f)
                }, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                race.Step(TestScene.DeltaTime);
                eachStep?.Invoke(nearest % line.Count);
            }
            return seconds;

            Vector3 At(int point) => line[point % line.Count];

            float AngleTo(Vector3 target) => Vector3.SignedAngle(
                Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up), Vector3.ProjectOnPlane(target - body.position, Vector3.up), Vector3.up);
        }
    }
}
