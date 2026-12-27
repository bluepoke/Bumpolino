using System.Collections;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The beach Track with its Puddles, the Pier over the Sea and the crabs.</summary>
    public class BeachTests
    {
        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadBeach()
        {
            yield return TestScene.Load("Beach", withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            GameObject.Find("Scenery").SetActive(false);
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        int[] Pier => Enumerable.Range(0, track.CentreLine.Count).Where(track.IsPlanked).ToArray();

        [Test]
        public void There_are_many_Puddles_but_none_on_the_Pier()
        {
            Assert.That(track.Puddles.Count, Is.GreaterThanOrEqualTo(8));
            foreach (var puddle in track.Puddles)
                for (var metres = -puddle.length / 2f; metres <= puddle.length / 2f; metres++)
                    Assert.That(track.IsPlanked(Mathf.RoundToInt(puddle.metres + metres)), Is.False, $"{puddle.metres} m after the start");
        }

        [Test]
        public void The_Pier_leads_far_over_the_Sea_and_stays_dry()
        {
            var overWater = Pier.Where(point => track.LandHeightAt(track.CentreLine[point]) < track.WaterLevel - 0.5f).ToArray();
            Assert.That(overWater.Length, Is.GreaterThan(50));
            foreach (var point in Pier) Assert.That(track.IsWet(track.CentreLine[point]), Is.False);
            foreach (var point in Enumerable.Range(0, track.CentreLine.Count).Except(Pier))
                Assert.That(track.Land.HeightNear(track.CentreLine[point].x, track.CentreLine[point].z), Is.GreaterThan(track.WaterLevel), $"{point} m after the start");
        }

        [Test]
        public void The_railing_keeps_a_fast_Vehicle_on_the_Pier([Values(-1f, 1f)] float side)
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var middle = Pier[Pier.Length / 2];
            TestScene.Place(vehicle, track.CentreLine[middle] + Vector3.up * TestScene.RideHeight, Quaternion.LookRotation(track.RightAt(middle) * side + track.ForwardAt(middle)).eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * vehicle.Stats.topSpeed;
            TestScene.Simulate(2f, (vehicle, new VehicleInput { Throttle = 1f }));
            var place = vehicle.transform.position;
            Assert.That(Mathf.Abs(track.LaneOf(place, track.NearestPoint(place))), Is.LessThan(track.RoadWidth / 2f));
            Assert.That(place.y, Is.GreaterThan(track.CentreLine[middle].y));
        }

        [Test]
        public void Whoever_drives_into_the_Sea_gets_wet_and_is_brought_back()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            // On the sand to the west of the Pier.
            var place = new Vector3(-60f, 0f, 36f);
            TestScene.Place(vehicle, Ground.At(place).Value.point + Vector3.up * TestScene.RideHeight, 0f);
            var (wasWet, deepest) = (false, 0f);
            for (var second = 0; second < 10; second++)
            {
                TestScene.Simulate(1f, (vehicle, new VehicleInput { Throttle = 1f }));
                for (var step = 0; step < 60; step++) race.Step(TestScene.DeltaTime);
                wasWet |= track.IsWet(vehicle.transform.position + Vector3.down * TestScene.RideHeight);
                deepest = Mathf.Min(deepest, vehicle.transform.position.y);
                if (deepest < track.WaterLevel && !track.IsBesideRoad(vehicle.transform.position + Vector3.down * TestScene.RideHeight)) break;
            }
            Assert.That(wasWet, Is.True);
            Assert.That(deepest, Is.InRange(-4f, track.WaterLevel), "comes back before it is at the bottom of the Sea");
            Assert.That(track.IsBesideRoad(vehicle.transform.position + Vector3.down * TestScene.RideHeight), Is.False, $"at {vehicle.transform.position}");
        }

        [UnityTest]
        public IEnumerator A_Driver_who_is_ejected_at_the_shore_stays_out_of_the_Sea([Values(28f, 31f, 34f)] float north, [Values(0f, 16f)] float speed)
        {
            var vehicle = TestScene.Join();
            var place = new Vector3(-60f, 0f, north);
            TestScene.Place(vehicle, Ground.At(place).Value.point + Vector3.up * TestScene.RideHeight, 0f);
            vehicle.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * speed;
            var ejection = vehicle.GetComponent<Ejection>();
            Assert.That(ejection.TryBegin(new Impact(ownSpeed: 25f, othersSpeed: 0f, othersShareOfWeight: 1f)), Is.True);
            var driver = vehicle.transform.Find("Look/Driver");
            while (ejection.State.Phase == EjectionPhase.Flying)
            {
                ejection.Step(TestScene.DeltaTime);
                yield return null;
            }
            Assert.That(ejection.DriverPlace.y, Is.GreaterThan(track.WaterLevel - 0.5f));
            Assert.That(driver.position.y, Is.GreaterThan(track.WaterLevel - 0.5f));
        }

        [Test]
        public void Whoever_gets_beneath_the_Pier_is_brought_back()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var point = Pier.First(at => track.LandHeightAt(track.CentreLine[at]) < track.WaterLevel - 1.5f);
            var below = track.CentreLine[point];
            below.y = track.LandHeightAt(below) + 0.8f;
            TestScene.Place(vehicle, below, 0f);
            for (var second = 0; second < 5; second++)
            {
                TestScene.Simulate(1f, (vehicle, default(VehicleInput)));
                for (var step = 0; step < 60; step++) race.Step(TestScene.DeltaTime);
            }
            Assert.That(vehicle.transform.position.y, Is.GreaterThan(0f), $"at {vehicle.transform.position}");
        }

        [Test]
        public void A_Bot_beside_the_railing_finds_the_way_onto_the_Pier([Values(-9.5f, 9.5f)] float beside)
        {
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var from = Pier[0] + 4;
            // As if it had passed every Checkpoint so far.
            race.Accept(vehicle, new RaceProgress { CheckpointsPassed = 1 + Enumerable.Range(0, track.Checkpoints.Count).Count(i => track.PointOf(i) < from) }, 1);
            TestScene.Place(vehicle, Ground.At(track.PointBeside(from, beside) + Vector3.up * 2f).Value.point + Vector3.up * TestScene.RideHeight, Quaternion.LookRotation(track.ForwardAt(from)).eulerAngles.y);
            var bot = new Bot(vehicle, track, BotLevel.Hard, 0, race);
            for (var step = 0; step < 15 * 60 && !IsOnPier(); step++) TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
            Assert.That(IsOnPier(), Is.True, $"at {vehicle.transform.position}");

            bool IsOnPier() => !track.IsBesideRoad(vehicle.transform.position + Vector3.down * TestScene.RideHeight) && track.IsPlanked(track.NearestPoint(vehicle.transform.position) - 8);
        }

        [UnityTest]
        public IEnumerator Crabs_walk_across_the_road_and_back()
        {
            var crabs = Object.FindObjectsByType<MovingObstacle>();
            Assert.That(crabs.Length, Is.GreaterThanOrEqualTo(3));
            TestScene.Join();
            TestScene.WaitForGreen(race);
            var crab = crabs[0].GetComponent<Rigidbody>();
            var (left, right) = (0f, 0f);
            for (var frame = 0; frame < 20 * 15; frame++)
            {
                for (var step = 0; step < 3; step++)
                {
                    race.Step(TestScene.DeltaTime);
                    Physics.Simulate(TestScene.DeltaTime);
                }
                yield return null;
                var lane = track.LaneOf(crab.position, track.NearestPoint(crab.position));
                (left, right) = (Mathf.Min(left, lane), Mathf.Max(right, lane));
            }
            Assert.That(left, Is.LessThan(-3f));
            Assert.That(right, Is.GreaterThan(3f));
            Assert.That(right, Is.LessThan(track.RoadWidth / 2f));
        }
    }
}
