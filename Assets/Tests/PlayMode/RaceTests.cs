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
            TestScene.StartRace(race);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator A_Player_finishes_a_Race_over_five_laps_and_sees_that_it_is_over()
        {
            yield return null;
            Assert.That(TestScene.Shown("lap"), Is.EqualTo("Lap 1/5"));
            Assert.That(TestScene.Shown("message"), Is.Empty);
            Assert.That(TestScene.Results(), Is.Empty);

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
            Assert.That(TestScene.Shown("lap"), Is.EqualTo("Finished!"));
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "1st, Player 1, Finished!" }));
        }

        [UnityTest]
        public IEnumerator A_shortcut_across_the_grass_does_not_count_and_the_Player_is_led_back()
        {
            var line = track.RacingLine;
            var shortcut = line.Take(line.Count / 6).Concat(line.Skip(line.Count / 2)).ToList();

            Drive(shortcut, metres: line.Count * 0.6f);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<CheckpointGuide>().Checkpoint, Is.EqualTo(race.DueCheckpointOf(vehicle)));
            Assert.That(TestScene.Shown("message"), Is.Empty);

            Drive(shortcut, metres: line.Count * 0.5f);
            Assert.That(Lap, Is.EqualTo(1));
        }

        // Tries hundreds of ways, which takes almost the usual three minutes.
        [Test, Timeout(600000)]
        public void Cutting_across_the_grass_misses_too_much_or_gains_little()
        {
            var road = track.RacingLine;
            var body = vehicle.GetComponent<Rigidbody>();
            var counted = new List<(int leave, int back)>();
            var walls = GameObject.Find("Pit Lane").GetComponentsInChildren<Collider>();
            var honest = Object.Instantiate(race);
            honest.Enter(vehicle);
            TestScene.StartRace(honest);
            Move(honest, 0, road.Count + 2);
            Assert.That(honest.ProgressOf(vehicle).LapOf(honest.Configuration), Is.EqualTo(2), "the whole way round counts");

            for (var leave = 5; leave < road.Count; leave += 5)
                for (var skipped = 20; skipped <= road.Count / 2; skipped += 5)
                {
                    var back = leave + skipped;
                    if (back >= road.Count) continue;
                    if (skipped - Vector3.Distance(road[leave], road[back]) < 5f) continue;
                    if (IsWalledOff(road[leave], road[back])) continue;

                    var attempt = Object.Instantiate(race);
                    attempt.Enter(vehicle);
                    TestScene.StartRace(attempt);
                    Move(attempt, 0, leave);
                    for (var share = 0f; share < 1f; share += 0.02f) MoveTo(attempt, Vector3.Lerp(road[leave], road[back], share));
                    Move(attempt, back, road.Count + 2);
                    if (attempt.ProgressOf(vehicle).LapOf(attempt.Configuration) == 2) counted.Add((leave, back));
                    Object.Destroy(attempt.gameObject);
                }

            var fair = SecondsForLap(road);
            foreach (var (leave, back) in counted)
            {
                var metres = Vector3.Distance(road[leave], road[back]);
                var cut = Enumerable.Range(0, (int)metres).Select(i => Vector3.Lerp(road[leave], road[back], i / metres));
                var seconds = SecondsForLap(road.Take(leave).Concat(cut).Concat(road.Skip(back)).ToList());
                TestContext.WriteLine($"{leave} to {back}: {seconds:F1} s instead of {fair:F1} s");
                // A single Checkpoint may be left out, which can be worth a little.
                Assert.That(seconds, Is.GreaterThan(fair * 0.96f), $"from {leave} to {back}");
            }

            // With room for half a Vehicle.
            bool IsWalledOff(Vector3 from, Vector3 to) =>
                walls.Any(wall => Enumerable.Range(0, 51).Any(i => wall.bounds.SqrDistance(Vector3.Lerp(from, to, i / 50f)) < 2f * 2f));

            float SecondsForLap(IReadOnlyList<Vector3> line)
            {
                // One Race would be over after five of these laps.
                race = Object.Instantiate(race);
                race.Enter(vehicle);
                TestScene.StartRace(race);
                TestScene.Place(vehicle, road[0] + Vector3.up * 0.75f, heading: Quaternion.LookRotation(track.ForwardAt(0)).eulerAngles.y);
                return Drive(line, metres: line.Count);
            }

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
        public void Nobody_joins_right_in_front_of_a_Vehicle_that_comes_along()
        {
            // Heading for the place where the first Vehicle starts.
            var forward = vehicle.transform.forward;
            TestScene.Place(vehicle, vehicle.transform.position - forward * 20f, heading: vehicle.transform.eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = forward * 24f;

            var other = TestScene.Join();
            var place = other.transform.position;
            TestScene.Simulate(1.2f, (vehicle, new VehicleInput { Throttle = 1f }));

            Assert.That(Vector3.Distance(other.transform.position, place), Is.LessThan(0.5f), "was hit");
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

        /// <returns>How many seconds it took.</returns>
        float Drive(IReadOnlyList<Vector3> line, float metres)
        {
            var autopilot = new Autopilot(vehicle, line);
            var end = autopilot.Nearest + metres;
            var seconds = 0f;
            for (; autopilot.Nearest < end; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(metres / 5f), $"stuck at {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
                race.Step(TestScene.DeltaTime);
            }
            return seconds;
        }
    }
}
