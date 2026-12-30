using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The places on the grid of every Track, and what a Start Boost gains from them.</summary>
    [TestFixture("RaceCircuit"), TestFixture("City"), TestFixture("Desert"), TestFixture("Beach"), TestFixture("Mountains"), TestFixture("Forest"), TestFixture("PirateHarbour")]
    public class StartGridTests
    {
        const float SecondsOfStartBoost = 1.2f;

        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        readonly string scene;
        Track track;
        Race race;
        VehicleModels models;

        public StartGridTests(string scene) => this.scene = scene;

        [UnitySetUp]
        public IEnumerator LoadTrack()
        {
            yield return TestScene.Load(scene, withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            models = AssetDatabase.LoadAssetAtPath<VehicleModels>("Assets/Vehicles/Vehicle Models.asset");
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Each_place_is_clearly_behind_the_one_before()
        {
            var grid = LineUp();
            var length = grid.Max(vehicle => Shape(vehicle).size.z);
            for (var i = 1; i < grid.Length; i++)
                Assert.That(MetresBehindLine(grid[i]) - MetresBehindLine(grid[i - 1]), Is.GreaterThan(length), $"place {i} is behind the tail of the one before");
            Assert.That(MetresBehindLine(grid[0]), Is.GreaterThan(length / 2f), "nobody starts on the line");
        }

        [Test]
        public void All_places_are_on_dry_road_clear_of_everything_and_outside_of_the_Pit_Lane()
        {
            var grid = LineUp();
            Physics.SyncTransforms();
            for (var i = 0; i < grid.Length; i++)
            {
                var shape = Shape(grid[i]);
                foreach (var side in new[] { -0.5f, 0f, 0.5f })
                foreach (var end in new[] { -0.5f, 0f, 0.5f })
                {
                    var place = grid[i].transform.TransformPoint(new Vector3(side * shape.size.x, -TestScene.RideHeight, end * shape.size.z));
                    Assert.That(track.IsBesideRoad(place), Is.False, $"place {i} is on the road");
                    Assert.That(track.IsWet(place), Is.False, $"place {i} is dry");
                    Assert.That(track.IsInPitLane(place), Is.False, $"place {i} is not in the Pit Lane");
                }
                var inTheWay = Physics.OverlapBox(grid[i].transform.position + Vector3.up * 0.3f, new Vector3(shape.size.x / 2f, 0.5f, shape.size.z / 2f), grid[i].transform.rotation)
                    .Where(found => found.GetComponentInParent<Vehicle>() != grid[i]);
                Assert.That(inTheWay.Select(found => found.name), Is.Empty, $"place {i} is clear");
            }
        }

        [Test]
        public void Whoever_comes_first_gets_the_foremost_place()
        {
            var places = LineUp().Select(vehicle => vehicle.transform.position).ToArray();
            // Another Race on the same Track, in which nobody has been given a place.
            var another = Object.Instantiate(race);
            foreach (var place in places)
            {
                var vehicle = TestScene.JoinFromElsewhere(another);
                Assert.That(Vector3.Distance(vehicle.transform.position, place), Is.LessThan(0.1f));
            }
        }

        [Test]
        public void A_Start_Boost_touches_nobody_in_front_as_long_as_it_lasts()
        {
            var grid = LineUp();
            var places = grid.Select(vehicle => new Pose(vehicle.transform.position, vehicle.transform.rotation)).ToArray();
            var touched = new HashSet<Vehicle>();
            foreach (var vehicle in grid)
                vehicle.GetComponent<BumpCounter>().HitSomething += hit =>
                {
                    if (hit.Other && hit.Other.TryGetComponent<Vehicle>(out _)) touched.Add(vehicle);
                };

            foreach (var model in models.All)
            foreach (var modelInFront in models.All)
                for (var boosted = 1; boosted < grid.Length; boosted++)
                {
                    touched.Clear();
                    for (var i = 0; i < grid.Length; i++)
                    {
                        grid[i].Model = i == boosted ? model : modelInFront;
                        grid[i].PlaceAt(places[i].position, places[i].rotation);
                        grid[i].IsHeld = false;
                        grid[i].IsBoosted = i == boosted;
                    }
                    TestScene.Simulate(SecondsOfStartBoost, grid.Select(vehicle => (vehicle, FullThrottle)).ToArray());
                    Assert.That(touched, Is.Empty, $"{model.name} on place {boosted} behind a {modelInFront.name}");
                }
        }

        [Test]
        public void A_Start_Boost_from_the_back_gains_a_position()
        {
            var grid = LineUp();
            var last = grid[grid.Length - 1];
            // The least favourable ones.
            foreach (var vehicle in grid) vehicle.Model = models.All.Single(model => model.name == (vehicle == last ? "Buggy" : "Sports Car"));
            Assert.That(race.PositionOf(last), Is.EqualTo(8));

            Drive(SecondsOfStartBoost, vehicle => vehicle == last && !race.Clock.IsRunning ? default : FullThrottle);
            Assert.That(race.ProgressOf(last).HasTriedStartBoost && !race.ProgressOf(grid[0]).HasMissedCheckpoint);
            Assert.That(race.PositionOf(last), Is.LessThan(8));
        }

        [Test]
        public void Nobody_misses_a_Checkpoint_on_the_way_to_the_line_and_the_positions_are_those_on_the_grid()
        {
            // They come in another order than they stand.
            var places = new[] { 5, 0, 7, 2, 4, 1, 6, 3 };
            var entered = places.Select(place => Enter(place)).ToArray();
            var grid = entered.OrderBy(vehicle => places[System.Array.IndexOf(entered, vehicle)]).ToArray();

            Drive(TestScene.DeltaTime, _ => default);
            Assert.That(race.Standings, Is.EqualTo(grid));
            Drive(3f, _ => FullThrottle, () => Assert.That(grid.Select(vehicle => race.ProgressOf(vehicle).HasMissedCheckpoint), Has.None.True));
            Assert.That(grid.Select(vehicle => race.ProgressOf(vehicle).CheckpointsPassed), Is.All.GreaterThan(0), "all are past the line");
        }

        [Test]
        public void All_Players_on_this_PC_are_in_the_picture_at_the_start([Values(16f / 9f, 4f / 3f)] float screenShape)
        {
            var view = Camera.main;
            view.aspect = screenShape;
            var players = Object.FindAnyObjectByType<LocalPlayers>();
            // As far apart as a Cup can place them.
            var vehicles = new[] { 0, 1, 6, 7 }.Select(place => players.Join(new ScriptedControls(), entrant: new CupEntrant($"{place}", place, 0))).ToArray();
            view.GetComponent<SharedZoom>().Follow(TestScene.DeltaTime);
            foreach (var vehicle in vehicles)
            {
                var shape = Shape(vehicle);
                for (var corner = 0; corner < 8; corner++)
                {
                    var place = shape.center + Vector3.Scale(shape.size / 2f, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1));
                    var seen = view.WorldToViewportPoint(vehicle.transform.TransformPoint(place));
                    Assert.That(Mathf.Min(seen.x, seen.y), Is.GreaterThan(0f));
                    Assert.That(Mathf.Max(seen.x, seen.y), Is.LessThan(1f));
                }
            }
        }

        /// <summary>One on each place, from the front to the back.</summary>
        Vehicle[] LineUp() => Enumerable.Range(0, Race.StartPlaces).Select(Enter).ToArray();

        Vehicle Enter(int place)
        {
            var vehicle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            vehicle.GetComponent<PlayerControls>().enabled = false;
            race.Enter(vehicle, entrant: new CupEntrant($"{place}", place, 0));
            return vehicle;
        }

        /// <summary>m along the road.</summary>
        float MetresBehindLine(Vehicle vehicle) => track.CentreLine.Count - track.NearestPoint(vehicle.transform.position);

        /// <summary>The largest part of its bodywork.</summary>
        static BoxCollider Shape(Vehicle vehicle) => vehicle.GetComponents<BoxCollider>().OrderByDescending(box => box.size.z).First();

        /// <param name="until">Seconds after the green light.</param>
        void Drive(float until, System.Func<Vehicle, VehicleInput> input, System.Action observe = null)
        {
            while (!race.Clock.IsRunning || race.Clock.SecondsInPhase < until)
            {
                TestScene.Simulate(TestScene.DeltaTime, race.Standings.Select(vehicle => (vehicle, input(vehicle))).ToArray());
                race.Step(TestScene.DeltaTime);
                observe?.Invoke();
            }
        }
    }
}
