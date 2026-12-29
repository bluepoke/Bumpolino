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
    /// <summary>The mountain Track with its tunnel and its slopes.</summary>
    public class MountainTests
    {
        static readonly string[] Models = { "Mini", "Buggy", "Pickup", "Sports Car", "Bumper Car" };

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
            var roof = track.Roofs.Single();
            var tunnel = roof.stretch;
            for (var metres = tunnel.from + 2f; metres < tunnel.to - 2f; metres += 2f)
            {
                var road = track.PoseAt(metres, 0f).position;
                Assert.That(Physics.Raycast(road + Vector3.up * 60f, Vector3.down, out var hit, 60f), Is.True);
                Assert.That(hit.point.y - road.y, Is.GreaterThan(roof.height + 0.5f), $"at {metres} m");
            }
        }

        [UnityTest]
        public IEnumerator The_mountain_and_the_cross_on_it_turn_transparent_together_with_the_Roof()
        {
            Time.captureDeltaTime = 0.05f;
            var tunnel = track.Roofs.Single().stretch;
            var mountain = Object.FindAnyObjectByType<RoofLook>().transform.Find("Mountain").GetComponent<MeshRenderer>();
            var cross = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Single(renderer => renderer.name == "Mountain Summit Cross");
            var solid = cross.sharedMaterials;
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, tunnel.from - 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That((OpacityOf(mountain), OpacityOf(cross)), Is.EqualTo((1f, 1f)));
            Assert.That(mountain.sharedMaterial.renderQueue, Is.LessThan(2500), "drawn before the rings and marks on it");

            TestScene.PlaceOnRoad(track, vehicle, (tunnel.from + tunnel.to) / 2f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(OpacityOf(mountain), Is.LessThan(0.3f));
            Assert.That(OpacityOf(cross), Is.EqualTo(OpacityOf(mountain)));
            Assert.That(cross.sharedMaterials.All(material => material.HasProperty("_Opacity")), Is.True);

            TestScene.PlaceOnRoad(track, vehicle, tunnel.from - 8f);
            for (var frame = 0; frame < 20; frame++) yield return null;
            Assert.That(cross.sharedMaterials, Is.EqualTo(solid));

            static float OpacityOf(MeshRenderer renderer)
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                return properties.GetFloat("_Opacity");
            }
        }

        [Test]
        public void Uphill_is_noticeably_slower_than_downhill_but_fair_for_every_Vehicle()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var slopes = Enumerable.Range(20, track.CentreLine.Count - 40).OrderBy(at => track.CentreLine[at + 8].y - track.CentreLine[at - 8].y).ToArray();
            var (fall, climb) = (slopes.First(), slopes.Last());
            foreach (var (uphill, turnedBy) in new[] { (climb, 0f), (fall, 180f) })
            {
                var shares = Models.Select(model =>
                {
                    vehicle.Model = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset");
                    var (up, down, level) = (MetresFrom(uphill, turnedBy), MetresFrom(uphill, 180f - turnedBy), MetresFrom(20, 0f));
                    TestContext.WriteLine($"{model} at {uphill} m: {up:F1} m uphill, {down:F1} m downhill, {level:F1} m on level ground");
                    Assert.That(up / down, Is.LessThan(0.93f), $"{model} notices it");
                    Assert.That(up / level, Is.GreaterThan(0.65f), $"{model} gets up");
                    return up / level;
                }).ToArray();
                Assert.That(shares.Max() - shares.Min(), Is.LessThan(0.06f), "the same for all of them");
            }

            // How far one gets in a second from a standing start.
            float MetresFrom(int metres, float turnedBy)
            {
                TestScene.PlaceOnRoad(track, vehicle, metres, turnedBy: turnedBy);
                TestScene.Simulate(0.2f, (vehicle, default));
                var from = vehicle.transform.position;
                TestScene.Simulate(1f, (vehicle, new VehicleInput { Throttle = 1f }));
                return Vector3.Distance(from, vehicle.transform.position);
            }
        }

        [Test]
        public void A_Bot_that_was_left_on_top_of_the_tunnel_finds_the_way_through_it([Values(4f, 20f, 34f)] float metresPastEntrance)
        {
            var tunnel = track.Roofs.Single().stretch;
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            race.Accept(vehicle, new RaceProgress { CheckpointsPassed = 1 + Enumerable.Range(0, track.Checkpoints.Count).Count(i => track.PointOf(i) < tunnel.from) }, 1);
            var pose = track.PoseAt(tunnel.from + metresPastEntrance, 0f);
            Assert.That(Physics.Raycast(pose.position + Vector3.up * 40f, Vector3.down, out var top), Is.True);
            TestScene.Place(vehicle, top.point + Vector3.up, pose.rotation.eulerAngles.y);

            var bot = new Bot(vehicle, track, BotLevel.Hard, 0, race);
            for (var seconds = 0f; track.PointOf(race.DueCheckpointOf(vehicle).Value) is var due && due > tunnel.from && due < tunnel.to; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(40f), $"still at {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
                race.Step(TestScene.DeltaTime);
            }
        }

        [UnityTest]
        public IEnumerator A_Driver_who_is_ejected_in_the_tunnel_stays_in_it([Values(-4f, 0f, 4f)] float beside, [Values(-90f, -45f, 45f, 90f)] float turnedBy)
        {
            var tunnel = track.Roofs.Single().stretch;
            var vehicle = TestScene.Join();
            var pose = track.PoseAt((tunnel.from + tunnel.to) / 2f, beside);
            TestScene.Place(vehicle, pose.position + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y + turnedBy);
            var ejection = vehicle.GetComponent<Ejection>();
            Assert.That(ejection.TryBegin(new Impact(ownSpeed: 40f, othersSpeed: 0f, othersShareOfWeight: 1f)), Is.True);
            Assert.That(Mathf.Abs(track.LaneOf(ejection.DriverPlace, track.NearestPoint(ejection.DriverPlace))), Is.LessThan(track.RoadWidth / 2f));

            var driver = vehicle.transform.Find("Look/Driver");
            while (ejection.State.Phase == EjectionPhase.Flying)
            {
                ejection.Step(TestScene.DeltaTime);
                yield return null;
                var place = driver.position;
                var nearest = track.NearestPoint(place);
                // Looked for from below the Roof, which would be found otherwise.
                var ground = Ground.At(new Vector3(place.x, ejection.DriverPlace.y, place.z)).Value.point.y;
                Assert.That(Mathf.Abs(track.LaneOf(place, nearest)), Is.LessThan(track.RoadWidth / 2f + 1.5f), "behind the wall");
                Assert.That(place.y - ground, Is.InRange(0.05f, 7f));
            }
            Assert.That(Vector3.Distance(driver.position, ejection.DriverPlace), Is.LessThan(1.2f));
        }
    }
}
