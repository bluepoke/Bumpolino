using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>The hill, the wavy road and the banked curves of the race circuit.</summary>
    public class HeightTests
    {
        // Metres along the road from the start line.
        const int HillTop = 416;
        const int FirstWave = 273;
        const int EndOfWaves = 325;
        const int EasternCurve = 239;
        const int InnerCurve = 164;

        Track track;
        Race race;
        Vehicle vehicle;
        Rigidbody body;

        [UnityEngine.TestTools.UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            body = vehicle.GetComponent<Rigidbody>();
            TestScene.StartRace(race);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void The_road_leads_over_a_hill()
        {
            Assert.That(track.CentreLine[0].y, Is.EqualTo(0f).Within(0.01f), "flat at the start");
            Assert.That(track.CentreLine[HillTop].y, Is.GreaterThan(4f));
        }

        [Test]
        public void Part_of_the_road_is_wavy()
        {
            var heights = Enumerable.Range(FirstWave, EndOfWaves - FirstWave).Select(i => track.CentreLine[i].y).ToArray();
            var crests = Enumerable.Range(1, heights.Length - 2).Count(i => heights[i] > 0.3f && heights[i] >= heights[i - 1] && heights[i] > heights[i + 1]);
            Assert.That(crests, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void Curves_are_banked_towards_their_inside([Values(EasternCurve, InnerCurve)] int point)
        {
            var bend = Vector3.SignedAngle(track.ForwardAt(point - 5), track.ForwardAt(point + 5), Vector3.up);
            var outside = -Mathf.Sign(bend);
            var rise = track.PointBeside(point, outside * 4f).y - track.PointBeside(point, -outside * 4f).y;
            Assert.That(rise, Is.GreaterThan(2f));
        }

        [Test]
        public void The_ground_is_where_the_road_is_shown()
        {
            Physics.SyncTransforms();
            vehicle.gameObject.SetActive(false);
            for (var i = 0; i < track.CentreLine.Count; i++)
                foreach (var metres in new[] { -4.5f, 0f, 4.5f })
                {
                    var place = track.PointBeside(i, metres);
                    Assert.That(Physics.Raycast(place + Vector3.up * 10f, Vector3.down, out var hit, 30f), $"nothing at {place}");
                    Assert.That(hit.point.y, Is.EqualTo(place.y).Within(0.15f), $"at point {i}, {metres} m beside the middle");
                }
        }

        [Test]
        public void A_Vehicle_can_stand_on_a_banked_curve()
        {
            TestScene.Place(vehicle, track.CentreLine[EasternCurve] + Vector3.up * 1f, Quaternion.LookRotation(track.ForwardAt(EasternCurve)).eulerAngles.y);
            Simulate(4f, default);

            Assert.That(Vector3.Distance(body.position, track.CentreLine[EasternCurve]), Is.LessThan(2f), "stays");
            Assert.That(Vector3.Angle(body.rotation * Vector3.up, Vector3.up), Is.InRange(12f, 30f), "leans with the road");
            Assert.That(track.IsBesideRoad(body.position), Is.False);
        }

        [Test]
        public void The_grass_rises_and_falls_far_from_the_road_too()
        {
            var heights = GrassHeights().Where(spot => DistanceToRoad(spot) > 14f).Select(spot => spot.y).ToList();
            Assert.That(heights.Count, Is.GreaterThan(40));
            Assert.That(heights.Max() - heights.Min(), Is.GreaterThan(1.5f));
        }

        [Test]
        public void The_grass_is_uneven_in_small_too()
        {
            var unevenness = GrassHeights(beyond: 40f).Where(spot => DistanceToRoad(spot) > 25f)
                .Average(spot => Mathf.Abs(spot.y - (GroundAt(spot + Vector3.right * 3f).y + GroundAt(spot + Vector3.left * 3f).y) / 2f));
            TestContext.WriteLine($"{unevenness * 100f:F1} cm");
            Assert.That(unevenness, Is.GreaterThan(0.06f), "with large rolls alone it is about 4 cm");
        }

        [Test]
        public void There_is_no_steep_step_anywhere_beside_the_road()
        {
            foreach (var spot in GrassHeights().Where(spot => DistanceToRoad(spot) > 8.5f))
                foreach (var step in new[] { Vector3.right, Vector3.forward })
                    Assert.That(Mathf.Abs(GroundAt(spot + step).y - spot.y), Is.LessThan(0.8f), $"at {spot}");
        }

        [Test]
        public void The_grass_meets_the_road()
        {
            for (var i = 0; i < track.CentreLine.Count; i += 2)
                foreach (var side in new[] { -1f, 1f })
                {
                    var edge = track.PointBeside(i, side * track.RoadWidth / 2f);
                    var grass = GroundAt(track.PointBeside(i, side * (track.RoadWidth / 2f + 0.6f)));
                    Assert.That(grass.y, Is.EqualTo(edge.y).Within(0.4f), $"at point {i}");
                }
        }

        [Test]
        public void There_is_no_fence_but_the_walls_of_the_Pit_Lane()
        {
            Assert.That(Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(box => box.gameObject != vehicle.gameObject && box.name != "Pit Wall"), Is.Empty);
        }

        [Test]
        public void The_grass_at_the_foot_of_the_hill_is_no_place_to_be_Reset_from()
        {
            var foot = GroundAt(track.PointBeside(HillTop, 20f)) + Vector3.up * 0.75f;
            TestScene.Place(vehicle, foot, 0f);
            Simulate(1.5f, default);

            Assert.That(Vector3.Distance(body.position, track.Checkpoints[0].Position), Is.GreaterThan(20f));
        }

        System.Collections.Generic.IEnumerable<Vector3> GrassHeights(float beyond = 0f)
        {
            vehicle.gameObject.SetActive(false);
            Physics.SyncTransforms();
            for (var x = -86f - beyond; x <= 81f + beyond; x += 3f)
                for (var z = -47f - beyond; z <= 50f + beyond; z += 3f)
                    yield return GroundAt(new Vector3(x, 0f, z));
        }

        float DistanceToRoad(Vector3 place) =>
            track.CentreLine.Min(point => Vector2.Distance(new Vector2(point.x, point.z), new Vector2(place.x, place.z)));

        static Vector3 GroundAt(Vector3 place)
        {
            Assert.That(Physics.Raycast(new Vector3(place.x, 30f, place.z), Vector3.down, out var hit, 60f), $"no ground at {place}");
            return hit.point;
        }

        [Test]
        public void At_full_speed_over_hill_and_waves_a_Vehicle_lands_on_its_wheels(
            [Values(FirstWave - 25, HillTop - 70)] int from)
        {
            var line = track.CentreLine;
            TestScene.Place(vehicle, line[from] + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(from)).eulerAngles.y);
            body.linearVelocity = track.ForwardAt(from) * 24f;
            var autopilot = new Autopilot(vehicle, line);
            var tilt = 0f;
            var end = autopilot.Nearest + 100;
            for (var step = 0; autopilot.Nearest < end; step++)
            {
                Assert.That(step, Is.LessThan(20 * 60), $"stuck at {body.position}");
                Simulate(TestScene.DeltaTime, autopilot.Input());
                tilt = Mathf.Max(tilt, Vector3.Angle(body.rotation * Vector3.up, Vector3.up));
            }

            TestContext.WriteLine($"leans up to {tilt:F0} degrees");
            Assert.That(tilt, Is.LessThan(40f));
        }

        void Simulate(float seconds, VehicleInput input)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / TestScene.DeltaTime); step++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
                race.Step(TestScene.DeltaTime);
            }
        }
    }
}
