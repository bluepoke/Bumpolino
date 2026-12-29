using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>A small Track that crosses itself on a Bridge, with a Checkpoint on either level right there.</summary>
    public class BridgeTests
    {
        const int CheckpointBeneath = 3;
        const int CheckpointOnBridge = 9;
        Track track;
        Race race;

        int Beneath => track.PointOf(CheckpointBeneath);

        int OnBridge => track.PointOf(CheckpointOnBridge);

        [UnitySetUp]
        public IEnumerator LoadTrackWithBridge()
        {
            yield return TestScene.Load("BridgeTest");
            TestScene.LeaveOutPowerUpCrates();
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void The_Track_crosses_above_itself()
        {
            var apart = track.CentreLine[OnBridge] - track.CentreLine[Beneath];
            Assert.That(Vector3.ProjectOnPlane(apart, Vector3.up).magnitude, Is.LessThan(1.5f));
            Assert.That(apart.y, Is.GreaterThan(5f));
        }

        [Test]
        public void Vehicles_drive_over_and_beneath_the_Bridge_at_the_same_time()
        {
            var above = TestScene.Join();
            var below = TestScene.Join();
            TestScene.StartRace(race);
            Place(above, OnBridge - 25);
            Place(below, Beneath - 25);
            var (autopilotAbove, autopilotBelow) = (new Autopilot(above, track.CentreLine, 0.6f), new Autopilot(below, track.CentreLine, 0.6f));
            var closest = float.MaxValue;
            for (var seconds = 0f; seconds < 5f; seconds += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, (above, autopilotAbove.Input()), (below, autopilotBelow.Input()));
                race.Step(TestScene.DeltaTime);
                var apart = above.transform.position - below.transform.position;
                closest = Mathf.Min(closest, Vector3.ProjectOnPlane(apart, Vector3.up).magnitude);
            }
            Assert.That(closest, Is.LessThan(3f), "one above the other");
            AssertIsOnRoadPast(above, OnBridge + 15);
            AssertIsOnRoadPast(below, Beneath + 15);
        }

        [Test]
        public void Every_Checkpoint_counts_once_in_every_lap()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var autopilot = new Autopilot(vehicle, track.CentreLine);
            var passed = race.ProgressOf(vehicle).CheckpointsPassed;
            var goal = autopilot.Nearest + 2 * track.CentreLine.Count;
            for (var seconds = 0f; autopilot.Nearest < goal; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(90f), "gets stuck");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
                race.Step(TestScene.DeltaTime);
                var progress = race.ProgressOf(vehicle);
                Assert.That(progress.CheckpointsPassed, Is.InRange(passed, passed + 1), "none left out");
                Assert.That(progress.HasMissedCheckpoint, Is.False);
                passed = progress.CheckpointsPassed;
            }
            Assert.That(passed, Is.InRange(2 * 12, 2 * 12 + 1));
        }

        [Test]
        public void Whoever_drives_on_the_other_level_does_not_pass_a_Checkpoint([Values(-7f, 0f, 7f)] float beside)
        {
            foreach (var (checkpoint, otherLevel) in new[] { (CheckpointBeneath, OnBridge), (CheckpointOnBridge, Beneath) })
            {
                var mark = track.Checkpoints[checkpoint];
                var height = track.CentreLine[otherLevel].y - mark.Position.y + TestScene.RideHeight;
                var place = mark.Position + mark.Right * beside + Vector3.up * height;
                Assert.That(mark.IsPassed(place - mark.Forward, place + mark.Forward, out _, out _), Is.False);
            }
        }

        [Test]
        public void Positions_follow_the_road_and_not_who_is_above_whom()
        {
            // In front from the start, so that it does not drive into the one that waits.
            var ahead = TestScene.Join();
            var behind = TestScene.Join();
            TestScene.StartRace(race);
            var autopilots = new[] { behind, ahead }.Select(vehicle => new Autopilot(vehicle, track.CentreLine)).ToArray();
            // One waits, so that the other one is above it half a lap later.
            var steps = 0;
            for (; race.ProgressOf(behind).CheckpointsPassed < CheckpointBeneath + 1 || race.ProgressOf(ahead).CheckpointsPassed < CheckpointOnBridge + 1; steps++)
            {
                Assert.That(steps, Is.LessThan(60 * 60), "gets stuck");
                var isWaiting = race.ProgressOf(behind).CheckpointsPassed > CheckpointBeneath;
                TestScene.Simulate(TestScene.DeltaTime, (behind, isWaiting ? new VehicleInput { Handbrake = true } : autopilots[0].Input()), (ahead, autopilots[1].Input()));
                race.Step(TestScene.DeltaTime);
            }
            var apart = ahead.transform.position - behind.transform.position;
            Assert.That(Vector3.ProjectOnPlane(apart, Vector3.up).magnitude, Is.LessThan(25f));
            Assert.That(race.PositionOf(ahead), Is.EqualTo(1));
            Assert.That(race.MetresToFinish(behind) - race.MetresToFinish(ahead), Is.EqualTo(track.Length / 2f).Within(25f));
        }

        [Test]
        public void A_Reset_puts_a_Vehicle_back_on_its_own_level([Values] bool isOnBridge)
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var checkpoint = isOnBridge ? CheckpointOnBridge : CheckpointBeneath;
            var autopilot = new Autopilot(vehicle, track.CentreLine);
            while (race.ProgressOf(vehicle).CheckpointsPassed < checkpoint + 1)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
                race.Step(TestScene.DeltaTime);
            }
            var body = vehicle.GetComponent<Rigidbody>();
            body.rotation = vehicle.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
            for (var step = 0; step < 600 && vehicle.IsOverturned; step++) race.Step(TestScene.DeltaTime);

            Assert.That(vehicle.IsOverturned, Is.False, "was Reset");
            Assert.That(body.position.y, Is.EqualTo(track.CentreLine[track.PointOf(checkpoint)].y + TestScene.RideHeight).Within(0.3f));
        }

        [Test]
        public void Both_roads_are_smooth_up_to_their_edges_where_they_cross([Values(-6f, -3f, 0f, 3f, 6f)] float beside)
        {
            for (var metres = -8; metres <= 8; metres++)
            {
                Assert.That(track.IsBesideRoad(track.PointBeside(Beneath + metres, beside)), Is.False, $"beneath, {metres} m");
                Assert.That(track.IsBesideRoad(track.PointBeside(OnBridge + metres, beside)), Is.False, $"above, {metres} m");
            }
        }

        [Test]
        public void Nothing_reaches_into_the_road_beneath()
        {
            for (var metres = -12; metres <= 12; metres++)
                for (var beside = -6f; beside <= 6f; beside += 1f)
                {
                    var place = track.PointBeside(Beneath + metres, beside);
                    var ground = Ground.At(place + Vector3.up * TestScene.RideHeight);
                    Assert.That(ground?.point.y, Is.EqualTo(place.y).Within(0.03f), $"{metres} m, {beside} m beside");
                    Assert.That(Physics.CheckSphere(place + Vector3.up * 2.2f, 2f), Is.False, $"room at {metres} m, {beside} m beside");
                }
        }

        [Test]
        public void The_parapet_keeps_Vehicles_on_the_Bridge([Values(-1f, 1f)] float side)
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            Place(vehicle, OnBridge, turnedBy: side * 40f);
            // Along the ramp, too.
            TestScene.Simulate(2f, (vehicle, new VehicleInput { Throttle = 1f }));
            var place = vehicle.transform.position;
            var nearest = track.NearestPoint(place);
            Assert.That(nearest, Is.GreaterThan(OnBridge + 10), "goes on along it");
            Assert.That(place.y, Is.EqualTo(track.CentreLine[nearest].y + TestScene.RideHeight).Within(1f));
        }

        [Test]
        public void Whoever_has_fallen_off_the_Bridge_belongs_to_the_road_beneath()
        {
            var place = track.CentreLine[Beneath] + Vector3.up * TestScene.RideHeight;
            Assert.That(track.NearestPoint(place, last: OnBridge), Is.EqualTo(Beneath).Within(1));
        }

        [Test]
        public void Whoever_is_put_back_on_the_Bridge_belongs_to_the_road_there()
        {
            var place = track.CentreLine[OnBridge] + Vector3.up * TestScene.RideHeight;
            Assert.That(track.NearestPoint(place, last: Beneath), Is.EqualTo(OnBridge).Within(1));
        }

        [Test]
        public void Whoever_hops_beneath_the_Bridge_stays_on_the_road_there([Values(1f, 2.5f, 4f)] float height)
        {
            var place = track.CentreLine[Beneath] + Vector3.up * height;
            Assert.That(track.NearestPoint(place), Is.EqualTo(Beneath).Within(1));
            var checkpoint = track.Checkpoints[CheckpointOnBridge];
            Assert.That(checkpoint.IsPassed(place - checkpoint.Forward, place + checkpoint.Forward, out _, out _), Is.False);
        }

        [Test]
        public void What_is_laid_around_a_Vehicle_does_not_fall_off_the_Bridge([Values(-8f, -6.7f, 6.7f, 8f)] float beside)
        {
            var middle = Ground.At(track.PointBeside(OnBridge, beside / 2f) + Vector3.up * TestScene.RideHeight);
            var place = track.PointBeside(OnBridge, beside);
            Assert.That(Ground.Beside(middle, place + Vector3.up * TestScene.RideHeight).point.y, Is.EqualTo(place.y).Within(0.2f));
        }

        [UnityTest]
        public IEnumerator A_Driver_who_is_ejected_at_the_parapet_stays_on_the_Bridge([Values(-1f, 1f)] float side)
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            Place(vehicle, OnBridge, turnedBy: side * 90f, beside: side * 4f);
            var ejection = vehicle.GetComponent<Ejection>();
            Assert.That(ejection.TryBegin(new Rules.Impact(30f, 0f, 1f)), Is.True);
            var driver = vehicle.transform.Find("Look/Driver");
            for (var seconds = 0f; ejection.State.IsDriverOut; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(15f), "never gets back in");
                Assert.That(ejection.DriverPlace.y, Is.GreaterThan(track.CentreLine[OnBridge].y - 0.5f));
                ejection.Step(TestScene.DeltaTime);
                yield return null;
                Assert.That(driver.position.y, Is.GreaterThan(track.CentreLine[OnBridge].y - 0.3f), "falls off");
            }
        }

        [Test]
        public void Bots_race_over_and_beneath_the_Bridge()
        {
            var vehicles = Enumerable.Range(0, 4).Select(_ => TestScene.Join()).ToArray();
            TestScene.StartRace(race);
            var bots = vehicles.Select((vehicle, i) => new Bot(vehicle, track, BotLevel.Hard, i, race)).ToArray();
            var seconds = 0f;
            for (; vehicles.Any(vehicle => !race.ProgressOf(vehicle).HasFinished) && seconds < 150f; seconds += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, vehicles.Select((vehicle, i) => (vehicle, bots[i].ReadInput())).ToArray());
                race.Step(TestScene.DeltaTime);
            }
            TestContext.WriteLine($"{seconds:F0} s for {race.Laps} laps");
            Assert.That(vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished), Is.EqualTo(vehicles.Length));
        }

        [Test]
        public void A_Bridge_can_be_placed_on_any_Track()
        {
            const int Middle = 330;
            JsonUtility.FromJsonOverwrite("{\"bridges\":[]}", track);
            track.Refresh();
            var before = track.CentreLine[Middle].y;
            Assert.That(new BridgeShape(track).Vertices, Is.Empty);

            JsonUtility.FromJsonOverwrite("{\"bridges\":[{\"stretch\":{\"from\":270,\"to\":390},\"ramp\":45,\"height\":6}]}", track);
            track.Refresh();
            Assert.That(track.CentreLine[Middle].y, Is.EqualTo(before + 6f).Within(0.01f));
            Assert.That(track.CentreLine[260].y, Is.LessThan(3f));
            Assert.That(new BridgeShape(track).Vertices, Is.Not.Empty);
        }

        [UnityTest]
        public IEnumerator A_Vehicle_beneath_the_Bridge_shows_through_in_its_colour([Values] bool isHidden)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Nothing is drawn without a graphics card.");
            var vehicle = TestScene.Join();
            Place(vehicle, isHidden ? Beneath : OnBridge);
            var camera = Camera.main;
            foreach (var part in camera.GetComponents<MonoBehaviour>()) if (part is SharedZoom or FinishView) part.enabled = false;
            camera.transform.position = track.CentreLine[OnBridge] + new Vector3(0f, 30f, -1f);
            camera.transform.LookAt(vehicle.transform);
            var screen = new RenderTexture(200, 200, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = screen;
            for (var frame = 0; frame < 3; frame++) yield return null;

            var picture = new Texture2D(200, 200);
            RenderTexture.active = screen;
            picture.ReadPixels(new Rect(0, 0, 200, 200), 0, 0);
            RenderTexture.active = null;
            var colour = vehicle.GetComponent<MarkerBearer>().Marker.Colour;
            // All over, whereas a Vehicle in full view also shows its roof, its windows and its Driver.
            var middle = Enumerable.Range(0, 400).Select(i => picture.GetPixel(90 + i % 20, 90 + i / 20)).ToArray();
            var share = middle.Count(pixel => Mathf.Abs(pixel.r - colour.r) + Mathf.Abs(pixel.g - colour.g) + Mathf.Abs(pixel.b - colour.b) < 0.35f) / 400f;
            Assert.That(share, isHidden ? Is.GreaterThan(0.8f) : Is.LessThan(0.6f));
        }

        void Place(Vehicle vehicle, int point, float turnedBy = 0f, float beside = 0f)
        {
            var place = track.PoseAt(point, beside);
            vehicle.PlaceAt(place.position + place.up * TestScene.RideHeight, place.rotation * Quaternion.Euler(0f, turnedBy, 0f));
            Physics.SyncTransforms();
        }

        void AssertIsOnRoadPast(Vehicle vehicle, int point)
        {
            var place = vehicle.transform.position;
            var nearest = track.NearestPoint(place);
            Assert.That(nearest, Is.InRange(point, point + 100));
            Assert.That(Mathf.Abs(track.LaneOf(place, nearest)), Is.LessThan(track.RoadWidth / 2f));
        }
    }
}
