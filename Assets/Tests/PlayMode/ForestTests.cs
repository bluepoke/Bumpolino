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
    /// <summary>The forest Track with its dirt road, the River, the two Fords and the Plank Bridge.</summary>
    public class ForestTests
    {
        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadForest()
        {
            yield return TestScene.Load("Forest");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        /// <summary>The points of the centre line that belong together, in the order of the road.</summary>
        List<int[]> Stretches(System.Func<int, bool> isPart)
        {
            var found = new List<List<int>>();
            for (var i = 0; i < track.CentreLine.Count; i++)
            {
                if (!isPart(i)) continue;
                if (i == 0 || !isPart(i - 1)) found.Add(new List<int>());
                found[^1].Add(i);
            }
            return found.Select(points => points.ToArray()).ToList();
        }

        bool IsAboveRiver(int point) => track.River.Covers(track.CentreLine[point].x, track.CentreLine[point].z);

        [Test]
        public void The_road_leads_twice_through_the_River_and_once_over_it_on_planks()
        {
            var crossings = Stretches(IsAboveRiver);
            Assert.That(crossings.Count, Is.EqualTo(3));
            Assert.That(crossings.Count(points => points.All(track.IsPlanked)), Is.EqualTo(1), "on planks");
            Assert.That(crossings.Count(points => points.All(point => track.IsWet(track.CentreLine[point]))), Is.EqualTo(2), "through the water");
            foreach (var point in Enumerable.Range(0, track.CentreLine.Count).Where(track.IsPlanked))
                Assert.That(track.IsWet(track.CentreLine[point]), Is.False);
        }

        [Test]
        public void The_River_runs_down_across_the_whole_Track_and_never_dries_out()
        {
            var line = track.River.Line;
            var road = track.CentreLine;
            // It springs inside the circuit. Otherwise the road could not cross it three times.
            var (west, east) = (road.Min(point => point.x), road.Max(point => point.x));
            Assert.That(line[0].x, Is.LessThan(Mathf.Lerp(west, east, 0.15f)));
            Assert.That(line[^1].x, Is.GreaterThan(east));
            for (var i = 1; i < line.Count; i++) Assert.That(line[i].y, Is.LessThanOrEqualTo(line[i - 1].y));
            foreach (var point in line)
            {
                if (Mathf.Abs(point.x) > 120f) continue;
                Assert.That(Ground.At(point)?.point.y ?? track.Land.HeightAt(point.x, point.z), Is.LessThan(point.y - 0.1f).Or.GreaterThan(point.y + 1f), $"at {point}");
            }
        }

        [Test]
        public void The_road_climbs_and_falls_by_several_metres()
        {
            var heights = track.CentreLine.Select(point => point.y).ToArray();
            Assert.That(heights.Max() - heights.Min(), Is.GreaterThan(5f));
        }

        [Test]
        public void A_Vehicle_drives_through_both_Fords_without_a_Reset()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            foreach (var ford in Stretches(point => IsAboveRiver(point) && !track.IsPlanked(point)))
            {
                var start = ford[0] - 12;
                TestScene.Place(vehicle, track.CentreLine[start] + Vector3.up * TestScene.RideHeight, Quaternion.LookRotation(track.ForwardAt(start)).eulerAngles.y);
                var wasWet = false;
                for (var step = 0; step < 240 && track.NearestPoint(vehicle.transform.position) < ford[^1] + 8; step++)
                {
                    TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));
                    race.Step(TestScene.DeltaTime);
                    wasWet |= track.IsWet(vehicle.transform.position + Vector3.down * TestScene.RideHeight);
                    Assert.That(track.IsTooDeep(vehicle.transform.position), Is.False);
                }
                Assert.That(wasWet, Is.True);
                Assert.That(track.NearestPoint(vehicle.transform.position), Is.GreaterThanOrEqualTo(ford[^1] + 8), "gets out of the water");
            }
        }

        [Test]
        public void The_road_is_of_earth_and_less_grippy_than_asphalt()
        {
            Assert.That(track.IsUnpaved, Is.True);
            Assert.That(track.Grip, Is.LessThan(0.9f));
            Assert.That(Object.FindAnyObjectByType<RoadSurface>().GetComponent<Renderer>().sharedMaterials.Select(material => material.name), Has.None.EqualTo("Asphalt"));
        }

        [Test]
        public void A_Vehicle_slides_farther_to_the_side_on_earth_than_on_asphalt()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.Place(vehicle, track.CentreLine[20] + Vector3.up * TestScene.RideHeight, 90f);
            TestScene.Simulate(1f, (vehicle, default));
            body.linearVelocity = vehicle.transform.right * 6f;
            TestScene.Simulate(0.1f, (vehicle, default));
            var slowedDownBy = 6f - Mathf.Abs(Vector3.Dot(body.linearVelocity, vehicle.transform.right));
            Assert.That(slowedDownBy, Is.InRange(0.5f, vehicle.Stats.grip * 0.1f * 0.9f));
        }
    }
}
