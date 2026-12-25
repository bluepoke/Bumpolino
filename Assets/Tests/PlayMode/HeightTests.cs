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
        const int HillTop = 320;
        const int FirstWave = 210;
        const int EndOfWaves = 250;
        const int EasternCurve = 184;
        const int InnerCurve = 126;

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
        public void The_grass_at_the_foot_of_the_hill_is_no_place_to_be_Reset_from()
        {
            var bend = Vector3.SignedAngle(track.ForwardAt(HillTop - 5), track.ForwardAt(HillTop + 5), Vector3.up);
            var outside = bend > 0f ? -1 : 1;
            var foot = track.VergeFoot(HillTop, outside) + track.RightAt(HillTop) * (outside * 2.5f);
            foot.y = 0.75f;
            TestScene.Place(vehicle, foot, 0f);
            Simulate(3f, default);

            Assert.That(Vector3.ProjectOnPlane(body.position - foot, Vector3.up).magnitude, Is.LessThan(3f));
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
