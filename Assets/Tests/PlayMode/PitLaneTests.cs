using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Refuels on the race circuit with scripted inputs, faster than real time.</summary>
    public class PitLaneTests
    {
        const float SlowEnough = 9f;

        Track track;
        Race race;
        Vehicle vehicle;
        IReadOnlyList<Vector3> throughPitLane;

        RaceProgress Progress => race.ProgressOf(vehicle);

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit", withRefuelling: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            TestScene.StartRace(race);
            throughPitLane = track.RacingLine.Select(ThroughBays).ToArray();
        }

        /// <summary>Through the row of bays beside the road.</summary>
        Vector3 ThroughBays(Vector3 onRoad, int point)
        {
            if (!track.HasPitLaneAt(point, out var left, out _)) return onRoad;
            var bay = track.RefuellingBays[0].position;
            var beside = Vector3.Dot(bay - track.CentreLine[track.NearestPoint(bay)], track.RightAt(track.NearestPoint(bay)));
            const float MetresToGetClearOfWall = 7f;
            return Vector3.Lerp(onRoad, track.PointBeside(point, beside), (-track.RoadWidth / 2f - left) / MetresToGetClearOfWall);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void A_Race_can_be_finished_comfortably_with_exactly_one_stop([Values(2, 3)] int lapsBeforeStop)
        {
            var line = track.RacingLine;
            var least = 1f;
            Drive(line, track.CentreLine.Count * (lapsBeforeStop - 0.5f));
            DriveOn(throughPitLane, track.CentreLine.Count, slowInPitLane: true);
            DriveOn(line, track.CentreLine.Count * (5 - lapsBeforeStop));
            TestContext.WriteLine($"never less than {least:P0} in the tank");
            Assert.That(Progress.HasFinished, Is.True);
            Assert.That(least, Is.GreaterThan(0.05f), "never close to running out");

            void DriveOn(IReadOnlyList<Vector3> way, float metres, bool slowInPitLane = false) => Drive(way, metres, slowInPitLane, () =>
            {
                least = Mathf.Min(least, Progress.Fuel);
                return Progress.HasFinished;
            });
        }

        [UnityTest]
        public IEnumerator An_empty_tank_makes_slow_but_the_Pit_Lane_can_still_be_reached()
        {
            var laps = 0f;
            for (; !Progress.IsLimping; laps += 10f / track.CentreLine.Count)
            {
                Assert.That(laps, Is.LessThan(4f), "never runs out of fuel");
                Drive(track.RacingLine, 10f);
            }
            TestContext.WriteLine($"empty after {laps:F1} laps");
            Drive(track.RacingLine, 40f);
            yield return null;
            Assert.That(vehicle.ForwardSpeed, Is.InRange(0.2f * vehicle.Stats.topSpeed, 0.32f * vehicle.Stats.topSpeed));
            Assert.That(TestScene.Shown("place"), Is.Empty, "a pump symbol instead of the position");

            for (var driven = 0f; Progress.IsLimping; driven += 10f)
            {
                Assert.That(driven, Is.LessThan(track.CentreLine.Count + 20f), "never gets there");
                Drive(throughPitLane, 10f, slowInPitLane: true);
            }
            Drive(throughPitLane, 10f, slowInPitLane: true);
            yield return null;
            Assert.That(Progress.Fuel, Is.GreaterThan(0.1f));
            Assert.That(TestScene.Shown("place"), Is.EqualTo("1"));
        }

        [Test]
        public void A_Player_can_leave_the_Pit_Lane_with_a_partly_filled_tank_and_the_lap_counts()
        {
            Drive(track.RacingLine, track.CentreLine.Count * 1.8f);
            Drive(throughPitLane, track.CentreLine.Count * 0.2f - 10f, slowInPitLane: true, until: () => Progress.Fuel > 0.6f);
            var refuelled = Progress.Fuel;
            Drive(throughPitLane, 80f);

            Assert.That(refuelled, Is.InRange(0.55f, 0.7f));
            Assert.That(Progress.Fuel, Is.InRange(refuelled - 0.1f, refuelled));
            Assert.That(Progress.HasMissedCheckpoint, Is.False);
            Assert.That(Progress.LapOf(race.Configuration), Is.EqualTo(3));
        }

        [Test]
        public void Standing_on_the_road_beside_the_Pit_Lane_does_not_refuel()
        {
            Drive(track.RacingLine, track.CentreLine.Count);
            var before = Progress.Fuel;
            for (var beside = -4f; beside <= 4f; beside += 2f)
            {
                TestScene.Place(vehicle, track.PointBeside(2, beside) + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(2)).eulerAngles.y);
                for (var i = 0; i < 60; i++) race.Step(TestScene.DeltaTime);
            }
            Assert.That(Progress.Fuel, Is.LessThanOrEqualTo(before));
        }

        [Test]
        public void Each_of_the_eight_bays_refuels_but_not_the_way_between_them()
        {
            Assert.That(track.RefuellingBays.Count, Is.EqualTo(8));
            foreach (var bay in track.RefuellingBays) Assert.That(RefuelsAt(bay.position, bay.rotation), Is.True, $"at {bay.position}");

            for (var i = 0; i < 4; i++)
            {
                var (beside, across) = (track.RefuellingBays[i], track.RefuellingBays[i + 4]);
                Assert.That(RefuelsAt((beside.position + across.position) / 2f, beside.rotation), Is.False);
            }

            bool RefuelsAt(Vector3 place, Quaternion rotation)
            {
                Drive(track.RacingLine, 30f);
                TestScene.Place(vehicle, place + Vector3.up * 0.75f, rotation.eulerAngles.y);
                race.Step(TestScene.DeltaTime);
                var before = Progress.Fuel;
                for (var i = 0; i < 10; i++) race.Step(TestScene.DeltaTime);
                return Progress.Fuel > before;
            }
        }

        [Test]
        public void Walls_separate_the_bays_from_the_road_and_from_the_grass([Values(0, 3, 4, 7)] int number)
        {
            var bay = track.RefuellingBays[number];
            // Towards the side where no other bay is.
            var outwards = bay.rotation * (number < 4 ? Vector3.right : Vector3.left);
            TestScene.Place(vehicle, bay.position + Vector3.up * 0.75f, Quaternion.LookRotation(outwards).eulerAngles.y);
            for (var step = 0; step < 120; step++) TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));

            Assert.That(Vector3.Dot(vehicle.transform.position - bay.position, outwards), Is.LessThan(track.RefuellingBaySize.x / 2f), "m outwards");
        }

        [Test]
        public void The_Pit_Lane_is_as_smooth_as_the_road_and_nothing_stands_in_it()
        {
            var obstacles = Object.FindObjectsByType<FixedObstacle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var obstacle in obstacles) obstacle.transform.root.gameObject.SetActive(true);
            vehicle.gameObject.SetActive(false);
            Physics.SyncTransforms();
            var ground = track.GetComponent<TrackSurface>();
            var points = 0;
            for (var i = 0; i < track.CentreLine.Count; i++)
            {
                if (!track.HasPitLaneAt(i, out var left, out var right) || right - left < 1f) continue;
                points++;
                for (var beside = left + 0.3f; beside < right - 0.1f; beside += 0.5f)
                {
                    var place = track.PointBeside(i, beside);
                    Assert.That(Physics.Raycast(place + Vector3.up * 5f, Vector3.down, out var hit, 10f), Is.True);
                    Assert.That(hit.collider.gameObject, Is.SameAs(track.gameObject), $"something stands at point {i}, {beside} m");
                    Assert.That(hit.point.y, Is.EqualTo(place.y).Within(0.02f), $"at point {i}, {beside} m");
                    Assert.That(ground.IsRoughAt(hit.point), Is.False, $"at point {i}, {beside} m");
                }
            }
            Assert.That(points, Is.GreaterThan(40), "m long");
        }

        [UnityTest]
        public IEnumerator A_pump_symbol_blinks_above_a_Vehicle_that_is_low_on_fuel()
        {
            var symbol = vehicle.transform.Find("Fuel Warning").gameObject;
            var changes = 0;
            yield return Watch();
            Assert.That(changes, Is.Zero);
            Assert.That(symbol.activeInHierarchy, Is.False, "with a full tank");

            Drive(track.RacingLine, track.CentreLine.Count * 2.9f);
            Assert.That(Progress.IsLimping, Is.False);
            yield return Watch();
            Assert.That(changes, Is.InRange(4, 12), "in two seconds, not faster than three times a second");

            IEnumerator Watch()
            {
                Time.captureDeltaTime = 0.05f;
                yield return null;
                var wasShown = symbol.activeInHierarchy;
                for (var i = 0; i < 40; i++)
                {
                    yield return null;
                    if (symbol.activeInHierarchy != wasShown) changes++;
                    wasShown = symbol.activeInHierarchy;
                }
                Time.captureDeltaTime = 0f;
            }
        }

        [Test]
        public void Without_refuelling_no_fuel_is_used()
        {
            race.HasRefuelling = false;
            Drive(track.RacingLine, track.CentreLine.Count);
            Assert.That(Progress.Fuel, Is.EqualTo(1f));
        }

        void Drive(IReadOnlyList<Vector3> line, float metres, bool slowInPitLane = false, System.Func<bool> until = null)
        {
            var autopilot = new Autopilot(vehicle, line);
            var end = autopilot.Nearest + metres;
            for (var seconds = 0f; autopilot.Nearest < end && until?.Invoke() != true; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(metres / 3f + 5f), $"stuck at {vehicle.transform.position}");
                var input = autopilot.Input();
                if (slowInPitLane && track.HasPitLaneAt(autopilot.Nearest % line.Count, out _, out _))
                    input.Throttle = Mathf.Clamp((SlowEnough - vehicle.ForwardSpeed) / 2f, -1f, 1f);
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
                race.Step(TestScene.DeltaTime);
            }
        }
    }
}
