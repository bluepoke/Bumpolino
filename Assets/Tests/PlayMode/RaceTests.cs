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

        int Lap => race.ProgressOf(vehicle).LapOf(race.Configuration);

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator A_Player_finishes_a_Race_over_five_laps_and_sees_that_it_is_over()
        {
            yield return null;
            Assert.That(Shown("lap"), Is.EqualTo("Lap 1 / 5"));
            Assert.That(Shown("warning") + Shown("finish"), Is.Empty);

            var seconds = Drive(track.RacingLine, metres: 10f);
            for (var lap = 1; lap <= 5; lap++)
            {
                Assert.That(race.ProgressOf(vehicle).HasFinished, Is.False);
                Assert.That(Lap, Is.EqualTo(lap));
                seconds += Drive(track.RacingLine, metres: track.RacingLine.Count);
            }
            yield return null;

            TestContext.WriteLine($"{seconds:F0} s for five laps");
            Assert.That(race.ProgressOf(vehicle).HasFinished, Is.True);
            Assert.That(Shown("lap"), Is.EqualTo("Finished!"));
            Assert.That(Shown("finish"), Is.EqualTo("Finished!"));
        }

        [UnityTest]
        public IEnumerator A_shortcut_across_the_grass_does_not_count_and_the_Player_is_told()
        {
            var line = track.RacingLine;
            var shortcut = line.Take(line.Count / 6).Concat(line.Skip(line.Count / 2)).ToList();

            Drive(shortcut, metres: line.Count * 0.6f);
            yield return null;
            Assert.That(Shown("warning"), Is.EqualTo("Go back, you missed a part!"));

            Drive(shortcut, metres: line.Count * 0.5f);
            Assert.That(Lap, Is.EqualTo(1));
        }

        [Test]
        public void Cutting_across_the_grass_misses_a_part_wherever_it_would_save_time()
        {
            var road = track.CentreLine;
            var body = vehicle.GetComponent<Rigidbody>();
            var counted = new List<string>();
            var honest = Object.Instantiate(race);
            honest.Enter(vehicle);
            Move(honest, 0, road.Count + 2);
            Assert.That(honest.ProgressOf(vehicle).LapOf(honest.Configuration), Is.EqualTo(2), "the whole way round counts");

            for (var leave = 5; leave < road.Count; leave += 5)
                for (var skipped = 20; skipped <= road.Count / 2; skipped += 5)
                {
                    var back = leave + skipped;
                    if (back >= road.Count) continue;
                    var saved = skipped - MetresOfRoadWorth(road[leave], road[back]);
                    if (saved < 5f) continue;

                    var attempt = Object.Instantiate(race);
                    attempt.Enter(vehicle);
                    Move(attempt, 0, leave);
                    for (var share = 0f; share < 1f; share += 0.02f) MoveTo(attempt, Vector3.Lerp(road[leave], road[back], share));
                    Move(attempt, back, road.Count + 2);
                    if (attempt.ProgressOf(vehicle).LapOf(attempt.Configuration) == 2) counted.Add($"{leave} to {back} saves {saved:F0} m");
                    Object.Destroy(attempt.gameObject);
                }
            Assert.That(counted, Is.Empty);

            // A metre of grass takes as long as two metres of road.
            float MetresOfRoadWorth(Vector3 from, Vector3 to) => Vector3.Distance(from, to) *
                (1f + Enumerable.Range(0, 50).Count(i => track.IsBesideRoad(Vector3.Lerp(from, to, i / 50f))) / 50f);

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
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.Zero);
        }

        [Test]
        public void The_Racing_Line_stays_on_the_road()
        {
            foreach (var point in track.RacingLine)
                Assert.That(track.CentreLine.Min(centre => Vector3.Distance(centre, point)), Is.LessThan(track.RoadWidth / 2f - 1f));
        }

        [Test]
        public void Every_Vehicle_has_its_own_progress()
        {
            var other = TestScene.Join();
            TestScene.Place(other, track.CentreLine[30] + Vector3.up * 0.75f + track.RightAt(30) * 20f, heading: 0f);
            race.Step(TestScene.DeltaTime);
            Drive(track.RacingLine, metres: track.RacingLine.Count + 15f);

            Assert.That(Lap, Is.EqualTo(2));
            Assert.That(race.ProgressOf(other).LapOf(race.Configuration), Is.EqualTo(1));
        }

        static string Shown(string label) =>
            Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q<Label>(label) is { resolvedStyle: { display: DisplayStyle.Flex } } shown ? shown.text : "";

        /// <param name="eachStep">Gets the nearest point of the line.</param>
        /// <returns>How many seconds it took.</returns>
        float Drive(IReadOnlyList<Vector3> line, float metres, System.Action<int> eachStep = null)
        {
            var pilot = new Autopilot(vehicle, line);
            var end = pilot.Nearest + metres;
            var seconds = 0f;
            for (; pilot.Nearest < end; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(metres / 5f), $"stuck at {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, pilot.Input()));
                race.Step(TestScene.DeltaTime);
                eachStep?.Invoke(pilot.Nearest % line.Count);
            }
            return seconds;
        }
    }
}
