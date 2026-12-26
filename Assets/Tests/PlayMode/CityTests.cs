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
            var movedAt = new Dictionary<Vehicle, (Vector3 place, float time)>();
            var longestStop = 0f;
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
                    if (!race.Clock.IsRunning || !movedAt.TryGetValue(vehicle, out var moved) || Vector3.Distance(moved.place, vehicle.transform.position) > 5f)
                        movedAt[vehicle] = (vehicle.transform.position, Time.time);
                    else longestStop = Mathf.Max(longestStop, Time.time - moved.time);
                }
            }
            var finished = bots.Vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished);
            TestContext.WriteLine($"{level}: winner after {winner:F0} s, {finished} finished, {limped.Count} limped, {resets} Resets, longest stop {longestStop:F0} s");
            // The Race may end just before one that was bumped again and again gets there.
            Assert.That(finished, Is.GreaterThanOrEqualTo(6));
            Assert.That(bots.Vehicles.Select(vehicle => race.ProgressOf(vehicle).LapOf(race.Configuration)), Is.All.EqualTo(race.Configuration.Laps), "all are at least in their last lap");
            Assert.That(longestStop, Is.LessThan(12f), "nobody gets stuck");
            Assert.That(refuelled.Count, Is.EqualTo(7));
            Assert.That(limped.Count, Is.LessThanOrEqualTo(1));
            Assert.That(resets, Is.LessThanOrEqualTo(2), "hardly ever stuck");
        }

        [UnityTest]
        public IEnumerator A_Bot_that_was_pushed_beside_the_underpass_finds_the_way_through_it(
            [Values(-5f, 1f, 8f, 28f)] float metresPastEntrance, [Values(-10f, 10f)] float beside, [Values(0f, 70f, 180f)] float turnedBy)
        {
            yield return LoadCity();
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            // As if it had passed every Checkpoint up to the one in the underpass.
            var entrance = track.Roofs[0].stretch.from;
            race.Accept(vehicle, new RaceProgress { CheckpointsPassed = 1 + track.Checkpoints.TakeWhile((_, i) => track.PointOf(i) < entrance).Count() }, 1);
            var pose = track.PoseAt(entrance + metresPastEntrance, beside);
            var ground = Ground.At(pose.position + Vector3.up * 8f).Value.point;
            TestScene.Place(vehicle, ground + Vector3.up * RideHeight, pose.rotation.eulerAngles.y + turnedBy);

            var bot = new Bot(vehicle, track, BotLevel.Hard, 0, race);
            var seconds = 0f;
            for (; !IsThrough(); seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(9f), $"still at {track.NearestPoint(vehicle.transform.position)} m, {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
                race.Step(TestScene.DeltaTime);
            }
            TestContext.WriteLine($"{seconds:F0} s");

            bool IsThrough()
            {
                var at = track.NearestPoint(vehicle.transform.position);
                var isPastIt = at > entrance + 50f && at < entrance + 70f;
                var isOnRoad = Mathf.Abs(track.LaneOf(vehicle.transform.position, at)) < track.RoadWidth / 2f;
                return isPastIt && isOnRoad && race.DueCheckpointOf(vehicle) is { } due && (track.PointOf(due) > at - 5 || due == 0);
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
        public IEnumerator The_Roof_turns_transparent_smoothly_and_only_while_a_Vehicle_is_beneath_it()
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
        public IEnumerator The_Roof_turns_transparent_for_a_Driver_who_was_ejected_beneath_it()
        {
            yield return LoadCity();
            Time.captureDeltaTime = 0.05f;
            var vehicle = TestScene.Join();
            Place(vehicle, track.Roofs[0].stretch.from - 8f);
            yield return null;
            vehicle.GetComponent<Ejection>().Accept(EjectionRules.Begin(), track.CentreLine[Mathf.RoundToInt(MiddleOfRoof)], 0f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(Object.FindAnyObjectByType<RoofLook>().Opacity, Is.LessThan(0.3f));
        }

        [UnityTest]
        public IEnumerator The_arch_over_a_missed_Checkpoint_fits_beneath_the_Roof()
        {
            yield return LoadCity();
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var covered = Enumerable.Range(0, track.Checkpoints.Count).Single(i => track.IsCovered(track.PointOf(i)));
            var checkpoint = track.Checkpoints[covered];
            Place(vehicle, track.PointOf(covered) + 40f);
            race.Accept(vehicle, new RaceProgress { CheckpointsPassed = covered - 1, HasMissedCheckpoint = true }, 1);
            yield return null;
            var guide = Object.FindAnyObjectByType<CheckpointGuide>();
            Assert.That(guide.Checkpoint, Is.EqualTo(covered));
            var arch = guide.transform.Find("Arch").GetComponent<MeshFilter>().sharedMesh.vertices;
            Assert.That(arch.Max(corner => corner.y), Is.InRange(checkpoint.Position.y + 3.5f, checkpoint.Position.y + track.Roofs[0].height));
            Assert.That(arch.Max(corner => Mathf.Abs(Vector3.Dot(corner - checkpoint.Position, checkpoint.Right))), Is.InRange(track.RoadWidth / 2f - 1f, track.RoadWidth / 2f + 0.05f));
        }

        [UnityTest]
        public IEnumerator A_Reset_keeps_clear_of_the_whole_tram()
        {
            yield return LoadCity(withObstacles: true);
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var tram = Object.FindAnyObjectByType<MovingObstacle>();
            var body = tram.GetComponent<Rigidbody>();
            var (line, collider) = (track.Checkpoints[0], vehicle.GetComponentInChildren<Collider>());
            foreach (var ahead in new[] { 3f, 4f, 5f, 6f })
            {
                while (Mathf.Abs(Vector3.Dot(body.position - line.Position, line.Forward) - ahead) > 0.2f || track.NearestPoint(body.position) > 10) race.Step(TestScene.DeltaTime);
                TestScene.Place(vehicle, line.Position + Vector3.down * 10f, 0f);
                race.Accept(vehicle, new RaceProgress { CheckpointsPassed = 1, SecondsHelpless = 1.99f }, 1);
                race.Step(TestScene.DeltaTime);
                Physics.SyncTransforms();
                Assert.That(Vector3.Distance(vehicle.transform.position, line.Position), Is.LessThan(5f), "Reset");
                Assert.That(Physics.ComputePenetration(tram.GetComponent<BoxCollider>(), body.position, body.rotation, collider, collider.transform.position, collider.transform.rotation, out _, out _), Is.False, $"{ahead} m ahead");
            }
        }

        [UnityTest]
        public IEnumerator The_walls_and_the_Roof_of_the_underpass_are_solid()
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
