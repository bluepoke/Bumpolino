using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The city Track with its Bridge, its underpass and the tram.</summary>
    public class CityTests
    {
        const float RideHeight = 0.75f;
        const float VehicleWidth = 2.1f;

        Track track;
        Race race;

        float MiddleOfRoof => (track.Roofs[0].stretch.from + track.Roofs[0].stretch.to) / 2f;

        int OnBridge => Enumerable.Range(0, track.CentreLine.Count).Where(track.IsOpenBelow).ElementAt(10);

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        IEnumerator LoadCity(bool withObstacles = false)
        {
            yield return TestScene.Load("City", withObstacles);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator The_whole_Track_fits_into_the_Full_Track_View([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            yield return LoadCity();
            var view = Camera.main;
            view.aspect = screenShape;
            var all = view.GetComponent<SharedZoom>().FullTrackView;
            view.transform.SetPositionAndRotation(all.position, all.rotation);
            for (var i = 0; i < track.CentreLine.Count; i++)
                foreach (var side in new[] { -1f, 1f })
                {
                    var seen = view.WorldToViewportPoint(track.PointBeside(i, side * track.RoadWidth / 2f));
                    Assert.That(seen.x, Is.InRange(0f, 1f));
                    Assert.That(seen.y, Is.InRange(0f, 1f));
                    Assert.That(seen.z, Is.InRange(view.nearClipPlane, view.farClipPlane));
                }
        }

        [UnityTest]
        public IEnumerator There_is_all_that_belongs_to_a_Track()
        {
            yield return LoadCity(withObstacles: true);
            Assert.That(track.RefuellingBays.Count, Is.EqualTo(8));
            Assert.That(Object.FindObjectsByType<PowerUpCrate>().Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<MovingObstacle>().Single().name, Does.StartWith("Tram"));
            Assert.That(Object.FindObjectsByType<LooseObstacle>().Length, Is.InRange(10, LooseObstacle.Most));
            Assert.That(track.CentreLine.Any(place => Vector3.ProjectOnPlane(place - track.CentreLine[OnBridge], Vector3.up).magnitude < 1.5f && place.y < track.CentreLine[OnBridge].y - 5f), "crosses beneath the Bridge");
        }

        [UnityTest]
        public IEnumerator Bots_finish_a_Race([Values] BotLevel level)
        {
            yield return SceneManager.LoadSceneAsync("City");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            var bots = Object.FindAnyObjectByType<Bots>();
            Random.InitState(1);
            bots.Level = level;
            race.HasRefuelling = true;
            Time.captureDeltaTime = 0.25f;
            // Stands in the way all the time.
            Object.FindAnyObjectByType<LocalPlayers>().Join(new ScriptedControls());

            var (limped, refuelled, resets) = (new HashSet<Vehicle>(), new HashSet<Vehicle>(), 0);
            var places = new Dictionary<Vehicle, Vector3>();
            var start = 0f;
            var winner = 0f;
            for (var giveUp = Time.time + 400f; race.Clock.Phase != RacePhase.Over;)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                yield return null;
                if (!race.Clock.IsRunning) start = Time.time;
                if (winner == 0f && race.Clock.Phase == RacePhase.LastChance) winner = Time.time - start;
                foreach (var vehicle in bots.Vehicles)
                {
                    if (race.ProgressOf(vehicle).IsLimping) limped.Add(vehicle);
                    if (track.IsInRefuellingBay(vehicle.transform.position)) refuelled.Add(vehicle);
                    // Farther than it can drive in that time.
                    if (places.TryGetValue(vehicle, out var last) && Vector3.Distance(last, vehicle.transform.position) > 12f)
                    {
                        resets++;
                        TestContext.WriteLine($"Reset from {track.NearestPoint(last)} m, {last}");
                    }
                    places[vehicle] = vehicle.transform.position;
                }
            }
            var finished = bots.Vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished);
            TestContext.WriteLine($"{level}: winner after {winner:F0} s, {finished} finished, {limped.Count} limped, {resets} Resets");
            Assert.That(finished, Is.EqualTo(7));
            Assert.That(refuelled.Count, Is.EqualTo(7));
            Assert.That(limped.Count, Is.LessThanOrEqualTo(1));
        }

        [UnityTest]
        public IEnumerator A_Bot_that_was_pushed_beside_the_underpass_finds_the_way_through_it(
            [Values(-5f, 1f, 8f, 28f)] float metresPastEntrance, [Values(-10f, 10f)] float beside, [Values(0f, 70f, 180f)] float turnedBy)
        {
            yield return LoadCity();
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            // All the Checkpoints before it are behind it.
            var entrance = track.Roofs[0].stretch.from;
            race.Accept(vehicle, new RaceProgress { CheckpointsPassed = 1 + track.Checkpoints.TakeWhile((_, i) => track.PointOf(i) < entrance).Count() }, 1);
            var pose = track.PoseAt(entrance + metresPastEntrance, beside);
            var ground = Ground.At(pose.position + Vector3.up * 8f).Value.point;
            TestScene.Place(vehicle, ground + Vector3.up * RideHeight, pose.rotation.eulerAngles.y + turnedBy);

            var bot = new Bot(vehicle, track, BotLevel.Hard, 0, race);
            var seconds = 0f;
            for (; track.NearestPoint(vehicle.transform.position) is var at && !(at > entrance + 50f && at < entrance + 70f && track.LaneOf(vehicle.transform.position, at) is > -6.5f and < 6.5f && race.DueCheckpointOf(vehicle) is { } due && (track.PointOf(due) > at - 5 || due == 0)); seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(9f), $"still at {at} m, {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
                race.Step(TestScene.DeltaTime);
            }
            TestContext.WriteLine($"{seconds:F0} s");
        }

        [UnityTest]
        public IEnumerator The_ground_is_where_the_road_is_shown()
        {
            yield return LoadCity();
            for (var i = 0; i < track.CentreLine.Count; i++)
                foreach (var metres in new[] { -6.3f, -3f, 0f, 3f, 6.3f })
                {
                    var place = track.PointBeside(i, metres);
                    Assert.That(Ground.At(place + Vector3.up * RideHeight)?.point.y, Is.EqualTo(place.y).Within(0.15f), $"at point {i}, {metres} m beside the middle");
                }
        }

        [UnityTest]
        public IEnumerator The_tram_has_room_all_the_way_round()
        {
            yield return LoadCity(withObstacles: true);
            var tram = Object.FindAnyObjectByType<MovingObstacle>();
            var size = tram.GetComponent<BoxCollider>().size;
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            tram.gameObject.SetActive(false);
            for (var i = 0; i < track.CentreLine.Count; i++)
            {
                var pose = track.PoseAt(i, tram.Beside);
                // Above what the road rises and falls along its length.
                var found = Physics.OverlapBox(pose.position + pose.up * 2.1f, new Vector3(size.x / 2f, 1.1f, size.z / 2f), pose.rotation);
                Assert.That(found.Select(other => other.name), Is.Empty, $"{i} m after the start");
            }
        }

        [UnityTest]
        public IEnumerator There_is_always_room_for_a_Vehicle_to_pass()
        {
            const float Step = 0.1f;
            yield return LoadCity(withObstacles: true);
            var tram = Object.FindAnyObjectByType<MovingObstacle>();
            var width = tram.GetComponent<BoxCollider>().size.x;
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            tram.gameObject.SetActive(false);
            Physics.SyncTransforms();
            for (var i = 0; i < track.CentreLine.Count; i++)
            {
                var (widest, room) = (0f, 0f);
                for (var beside = -track.RoadWidth / 2f; beside <= track.RoadWidth / 2f; beside += Step)
                {
                    var pose = track.PoseAt(i, beside);
                    // The tram can be beside any fixed Obstacle.
                    var isBlocked = Mathf.Abs(beside - tram.Beside) < width / 2f
                        || Physics.OverlapBox(pose.position + pose.up * RideHeight, new Vector3(Step / 2f, 0.3f, 2f), pose.rotation).Any(found => found.attachedRigidbody);
                    room = isBlocked ? 0f : room + Step;
                    widest = Mathf.Max(widest, room);
                }
                Assert.That(widest, Is.GreaterThan(VehicleWidth + 0.5f), $"{i} m after the start");
            }
        }

        [UnityTest]
        public IEnumerator The_roof_turns_transparent_smoothly_and_only_while_a_Vehicle_is_beneath_it()
        {
            yield return LoadCity();
            Time.captureDeltaTime = 0.05f;
            var roof = Object.FindAnyObjectByType<RoofLook>();
            var vehicles = new[] { TestScene.Join(), TestScene.Join() };
            Place(vehicles[0], track.Roofs[0].stretch.from - 8f);
            Place(vehicles[1], MiddleOfRoof, height: track.Roofs[0].height + 1.5f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(roof.Opacity, Is.EqualTo(1f), "nobody is beneath it, only in front and on top of it");

            Place(vehicles[0], MiddleOfRoof);
            var before = roof.Opacity;
            for (var frame = 0; frame < 20; frame++)
            {
                yield return null;
                Assert.That(before - roof.Opacity, Is.InRange(0f, 0.2f), "smoothly");
                before = roof.Opacity;
            }
            Assert.That(roof.Opacity, Is.LessThan(0.3f));

            // One more comes while the other one leaves.
            Place(vehicles[1], track.Roofs[0].stretch.from + 1f);
            Place(vehicles[0], track.Roofs[0].stretch.to + 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(roof.Opacity, Is.LessThan(0.3f));

            Place(vehicles[1], track.Roofs[0].stretch.from - 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(roof.Opacity, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator The_walls_and_the_roof_of_the_underpass_are_solid()
        {
            yield return LoadCity();
            var middle = track.CentreLine[Mathf.RoundToInt(MiddleOfRoof)] + Vector3.up * RideHeight;
            var right = track.RightAt(Mathf.RoundToInt(MiddleOfRoof));
            foreach (var way in new[] { right, -right })
            {
                Assert.That(Physics.Raycast(middle, way, out var wall, 20f));
                Assert.That(wall.distance, Is.EqualTo(track.RoadWidth / 2f).Within(0.2f));
            }
            Assert.That(Physics.Raycast(middle + Vector3.up * 15f, Vector3.down, out var top, 20f));
            Assert.That(top.point.y - middle.y, Is.GreaterThan(track.Roofs[0].height - RideHeight));
        }

        [UnityTest]
        public IEnumerator Every_Checkpoint_counts_once_in_every_lap()
        {
            yield return LoadCity();
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var autopilot = new Autopilot(vehicle, track.CentreLine, 0.8f);
            var passed = race.ProgressOf(vehicle).CheckpointsPassed;
            var goal = autopilot.Nearest + track.CentreLine.Count;
            for (var seconds = 0f; autopilot.Nearest < goal; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(90f), $"stuck at {track.NearestPoint(vehicle.transform.position)} m");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
                race.Step(TestScene.DeltaTime);
                var now = race.ProgressOf(vehicle).CheckpointsPassed;
                Assert.That(now, Is.InRange(passed, passed + 1), "none left out");
                passed = now;
            }
            Assert.That(passed, Is.InRange(track.Checkpoints.Count, track.Checkpoints.Count + 1));
        }

        void Place(Vehicle vehicle, float metres, float height = 0f)
        {
            var pose = track.PoseAt(metres, 0f);
            TestScene.Place(vehicle, pose.position + Vector3.up * (RideHeight + height), pose.rotation.eulerAngles.y);
        }
    }
}
