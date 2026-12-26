using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The mountain Track with its tunnel and its slopes.</summary>
    public class MountainTests
    {
        const float RideHeight = 0.75f;

        static readonly string[] Models = { "Mini", "Buggy", "Pickup", "Sports Car" };

        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadMountains()
        {
            yield return TestScene.Load("Mountains");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [Test]
        public void The_road_climbs_and_falls_a_lot()
        {
            Assert.That(track.CentreLine.Max(place => place.y) - track.CentreLine.Min(place => place.y), Is.GreaterThan(8f));
        }

        [Test]
        public void The_mountain_rises_above_the_whole_tunnel()
        {
            var tunnel = track.Roofs.Single().stretch;
            for (var metres = tunnel.from + 2f; metres < tunnel.to - 2f; metres += 2f)
            {
                var road = track.PoseAt(metres, 0f).position;
                Assert.That(Physics.Raycast(road + Vector3.up * 60f, Vector3.down, out var hit, 60f), Is.True);
                Assert.That(hit.point.y - road.y, Is.GreaterThan(track.Roofs[0].height + 0.5f), $"at {metres} m");
            }
        }

        [UnityTest]
        public IEnumerator The_mountain_turns_transparent_together_with_the_Roof()
        {
            Time.captureDeltaTime = 0.05f;
            var tunnel = track.Roofs.Single().stretch;
            var mountain = Object.FindAnyObjectByType<RoofLook>().transform.Find("Mountain").GetComponent<MeshRenderer>();
            var vehicle = TestScene.Join();
            Place(vehicle, tunnel.from - 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(Opacity(), Is.EqualTo(1f));

            Place(vehicle, (tunnel.from + tunnel.to) / 2f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(Opacity(), Is.LessThan(0.3f));

            float Opacity()
            {
                var properties = new MaterialPropertyBlock();
                mountain.GetPropertyBlock(properties);
                return properties.GetFloat("_Opacity");
            }
        }

        [Test]
        public void Uphill_is_noticeably_slower_than_downhill_but_fair_for_every_Vehicle()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var steepest = Enumerable.Range(20, track.CentreLine.Count - 40).OrderByDescending(at => track.CentreLine[at + 8].y - track.CentreLine[at - 8].y).First();
            var shares = Models.Select(model =>
            {
                vehicle.Model = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset");
                var (up, down, level) = (MetresFrom(steepest, 0f), MetresFrom(steepest, 180f), MetresFrom(20, 0f));
                TestContext.WriteLine($"{model}: {up:F1} m uphill, {down:F1} m downhill, {level:F1} m on level ground");
                Assert.That(up / down, Is.LessThan(0.93f), $"{model} notices it");
                Assert.That(up / level, Is.GreaterThan(0.7f), $"{model} gets up");
                return up / level;
            }).ToArray();
            Assert.That(shares.Max() - shares.Min(), Is.LessThan(0.06f), "the same for all of them");

            // How far one gets in a second from a standing start.
            float MetresFrom(int metres, float turnedBy)
            {
                Place(vehicle, metres, turnedBy);
                TestScene.Simulate(0.2f, (vehicle, default));
                var from = vehicle.transform.position;
                TestScene.Simulate(1f, (vehicle, new VehicleInput { Throttle = 1f }));
                return Vector3.Distance(from, vehicle.transform.position);
            }
        }

        void Place(Vehicle vehicle, float metres, float turnedBy = 0f)
        {
            var pose = track.PoseAt(metres, 0f);
            TestScene.Place(vehicle, pose.position + Vector3.up * RideHeight, pose.rotation.eulerAngles.y + turnedBy);
        }
    }
}
