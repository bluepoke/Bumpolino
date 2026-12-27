using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The city Track with its Bridge, its underpass and the tram.</summary>
    public class CityTests
    {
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
        public IEnumerator There_are_a_tram_and_a_road_beneath_the_Bridge()
        {
            yield return LoadCity(withObstacles: true);
            Assert.That(Object.FindObjectsByType<MovingObstacle>().Single().name, Does.StartWith("Tram"));
            Assert.That(track.CentreLine.Any(place => Vector3.ProjectOnPlane(place - track.CentreLine[OnBridge], Vector3.up).magnitude < 1.5f && place.y < track.CentreLine[OnBridge].y - 5f), "crosses beneath the Bridge");
        }

        [UnityTest]
        public IEnumerator Rails_are_shown_all_along_the_way_of_the_tram()
        {
            yield return LoadCity(withObstacles: true);
            var route = track.Routes[Object.FindAnyObjectByType<MovingObstacle>().RouteNumber - 1];
            var rails = Object.FindAnyObjectByType<TramRails>().GetComponent<MeshFilter>().sharedMesh.vertices;
            for (var metres = 0; metres < route.Length; metres += 5)
                Assert.That(rails.Min(place => Vector3.Distance(place, track.PoseAlong(route, metres).position)), Is.LessThan(2f), $"{metres} m after the start");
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
            TestScene.Place(vehicle, ground + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y + turnedBy);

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
        public IEnumerator A_Bot_that_was_pushed_down_beside_the_ramp_of_the_Bridge_gets_back_onto_the_road(
            [Values(314f, 318f, 324f)] float metres, [Values(-9.5f, -12f)] float beside, [Values(0f, 120f, 240f)] float turnedBy)
        {
            yield return LoadCity(withObstacles: true);
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            race.Accept(vehicle, new RaceProgress { CheckpointsPassed = 1 + track.Checkpoints.TakeWhile((_, i) => track.PointOf(i) < metres).Count() }, 1);
            var pose = track.PoseAt(metres, beside);
            TestScene.Place(vehicle, Ground.At(pose.position + Vector3.up * 3f).Value.point + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y + turnedBy);

            var bot = new Bot(vehicle, track, BotLevel.Medium, 0, race);
            for (var seconds = 0f; !IsOnRoad(); seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(12f), $"still at {track.NearestPoint(vehicle.transform.position)} m, {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
                race.Step(TestScene.DeltaTime);
            }

            bool IsOnRoad() => !track.IsBesideRoad(vehicle.transform.position + Vector3.down * TestScene.RideHeight);
        }

        [UnityTest]
        public IEnumerator The_tram_has_room_all_the_way_round_behind_houses_and_along_the_road()
        {
            yield return LoadCity(withObstacles: true);
            var tram = Object.FindAnyObjectByType<MovingObstacle>();
            var size = tram.GetComponent<BoxCollider>().size;
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            tram.gameObject.SetActive(false);
            var route = track.Routes[tram.RouteNumber - 1];
            var metresOnRoad = 0;
            for (var i = 0; i < route.Length; i++)
            {
                var pose = track.PoseAlong(route, i);
                if (!track.IsBesideRoad(pose.position)) metresOnRoad++;
                // Above what the road rises and falls along its length.
                var found = Physics.OverlapBox(pose.position + pose.up * 2.1f, new Vector3(size.x / 2f, 1.1f, size.z / 2f), pose.rotation);
                Assert.That(found.Select(other => other.name), Is.Empty, $"{i} m after the start");
            }
            Assert.That(metresOnRoad / route.Length, Is.InRange(0.3f, 0.7f));
        }

        [UnityTest]
        public IEnumerator The_Roof_turns_transparent_smoothly_and_only_while_a_Vehicle_is_beneath_it()
        {
            yield return LoadCity();
            Time.captureDeltaTime = 0.05f;
            var roof = Object.FindAnyObjectByType<RoofLook>();
            var vehicles = new[] { TestScene.Join(), TestScene.Join() };
            TestScene.PlaceOnRoad(track, vehicles[0], track.Roofs[0].stretch.from - 8f);
            TestScene.PlaceOnRoad(track, vehicles[1], MiddleOfRoof, height: track.Roofs[0].height + 1.5f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(roof.Opacity, Is.EqualTo(1f), "nobody is beneath it, only in front and on top of it");

            TestScene.PlaceOnRoad(track, vehicles[0], MiddleOfRoof);
            var before = roof.Opacity;
            for (var frame = 0; frame < 20; frame++)
            {
                yield return null;
                Assert.That(before - roof.Opacity, Is.InRange(0f, 0.2f), "smoothly");
                before = roof.Opacity;
            }
            Assert.That(roof.Opacity, Is.LessThan(0.3f));

            // One more comes while the other one leaves.
            TestScene.PlaceOnRoad(track, vehicles[1], track.Roofs[0].stretch.from + 1f);
            TestScene.PlaceOnRoad(track, vehicles[0], track.Roofs[0].stretch.to + 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(roof.Opacity, Is.LessThan(0.3f));

            TestScene.PlaceOnRoad(track, vehicles[1], track.Roofs[0].stretch.from - 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(roof.Opacity, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator The_Roof_turns_transparent_for_a_Driver_who_was_ejected_beneath_it()
        {
            yield return LoadCity();
            Time.captureDeltaTime = 0.05f;
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, track.Roofs[0].stretch.from - 8f);
            yield return null;
            vehicle.GetComponent<Ejection>().Accept(EjectionRules.Begin(new Impact(20f, 20f)), track.CentreLine[Mathf.RoundToInt(MiddleOfRoof)], 0f);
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
            TestScene.PlaceOnRoad(track, vehicle, track.PointOf(covered) + 40f);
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
            var middle = track.CentreLine[Mathf.RoundToInt(MiddleOfRoof)] + Vector3.up * TestScene.RideHeight;
            var right = track.RightAt(Mathf.RoundToInt(MiddleOfRoof));
            foreach (var way in new[] { right, -right })
            {
                Assert.That(Physics.Raycast(middle, way, out var wall, 20f));
                Assert.That(wall.distance, Is.EqualTo(track.RoadWidth / 2f).Within(0.2f));
            }
            Assert.That(Physics.Raycast(middle + Vector3.up * 15f, Vector3.down, out var top, 20f));
            Assert.That(top.point.y - middle.y, Is.GreaterThan(track.Roofs[0].height - TestScene.RideHeight));
        }
    }
}
