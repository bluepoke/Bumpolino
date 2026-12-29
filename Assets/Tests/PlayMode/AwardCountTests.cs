using System.Collections;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What a Race counts for the Awards, and that it gives them at its end.</summary>
    public class AwardCountTests
    {
        const float SecondsAtRest = 2f;

        Track track;
        Race race;
        Vehicle vehicle;
        Vehicle other;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit", withRefuelling: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            race.Laps = 1;
            vehicle = TestScene.Join();
            other = TestScene.Join();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Bumps_count_for_both_who_are_in_it_while_the_Race_runs()
        {
            RunIntoEachOther(speed: 8f);
            Assert.That(race.CountsOf(vehicle), Is.EqualTo(new AwardCounts()), "not before the green light");
            // Nobody is Bumped twice in a second.
            TestScene.Simulate(1f, (vehicle, default), (other, default));

            TestScene.StartRace(race);
            RunIntoEachOther(speed: 8f);
            foreach (var each in new[] { vehicle, other })
            {
                var counts = race.CountsOf(each);
                Assert.That((counts.BumpsCaused, counts.BumpsTaken, counts.CrashesCaused, counts.Ejections), Is.EqualTo((1, 1, 0, 0)));
            }

            EndRace(vehicle);
            var before = race.CountsOf(vehicle);
            TestScene.Simulate(1f, (vehicle, default), (other, default));
            RunIntoEachOther(speed: 8f);
            Assert.That(race.CountsOf(vehicle), Is.EqualTo(before), "not after the end");
        }

        [Test]
        public void Crashes_count_with_the_most_violent_of_ones_own()
        {
            TestScene.StartRace(race);
            RunIntoEachOther(speed: 20f);
            foreach (var each in new[] { vehicle, other })
            {
                var counts = race.CountsOf(each);
                Assert.That((counts.BumpsCaused, counts.BumpsTaken, counts.CrashesCaused, counts.Ejections), Is.EqualTo((0, 0, 1, 1)));
                Assert.That(counts.HardestJolt, Is.EqualTo(each.GetComponent<Ejection>().State.Jolt).And.InRange(15f, 25f));
            }

            var hardest = race.CountsOf(vehicle).HardestJolt;
            // The Driver is back and can be ejected again.
            while (vehicle.GetComponent<Ejection>().State.Phase != EjectionPhase.Seated) vehicle.GetComponent<Ejection>().Step(10f);
            CrashIntoBlock(speed: 15f);
            Assert.That(race.CountsOf(vehicle).Ejections, Is.EqualTo(2));
            Assert.That(race.CountsOf(vehicle).HardestJolt, Is.EqualTo(hardest), "this one was less violent");
            Assert.That(race.CountsOf(vehicle).CrashesCaused, Is.EqualTo(1), "nobody has caused it");
        }

        [Test]
        public void Power_Ups_count_when_they_are_used()
        {
            TestScene.StartRace(race);
            Assert.That(vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Shield), Is.True);
            Assert.That(race.CountsOf(vehicle).PowerUpsUsed, Is.Zero);
            TestScene.Simulate(0.5f, (vehicle, new VehicleInput { UsePowerUp = true }));
            Assert.That(race.CountsOf(vehicle).PowerUpsUsed, Is.EqualTo(1));
        }

        [Test]
        public void Time_in_the_water_and_beside_the_road_counts_until_the_own_finish()
        {
            TestScene.StartRace(race);
            var before = race.CountsOf(vehicle);
            Rest(vehicle, 30f, 0f);
            Assert.That(race.CountsOf(vehicle), Is.EqualTo(before), "on the dry road");

            var puddle = track.Puddles[0];
            Rest(vehicle, puddle.metres, puddle.beside);
            Assert.That(race.CountsOf(vehicle).SecondsInWater, Is.EqualTo(SecondsAtRest).Within(0.3f));
            Assert.That(race.CountsOf(vehicle).SecondsBesideRoad, Is.Zero);

            Rest(vehicle, 30f, -track.RoadWidth / 2f - 3f);
            Assert.That(race.CountsOf(vehicle).SecondsBesideRoad, Is.EqualTo(SecondsAtRest).Within(0.3f));

            Finish(vehicle);
            before = race.CountsOf(vehicle);
            Rest(vehicle, 30f, -track.RoadWidth / 2f - 3f);
            Assert.That(race.Clock.IsRunning, Is.True);
            Assert.That(race.CountsOf(vehicle), Is.EqualTo(before));
        }

        [Test]
        public void Missed_Checkpoints_and_Limp_Mode_count()
        {
            TestScene.StartRace(race);
            for (var i = 0; !race.ProgressOf(vehicle).IsLimping; i++)
            {
                Assert.That(i, Is.LessThan(500), "never runs out of fuel");
                TestScene.PlaceOnRoad(track, vehicle, 20f + 20f * (i % 2));
                race.Step(TestScene.DeltaTime);
            }
            var before = race.CountsOf(vehicle).SecondsLimping;
            Rest(vehicle, 30f, 0f);
            Assert.That(race.CountsOf(vehicle).SecondsLimping - before, Is.EqualTo(SecondsAtRest).Within(0.1f));

            Assert.That(race.CountsOf(vehicle).CheckpointsMissed, Is.Zero);
            Pass(6);
            Assert.That(race.ProgressOf(vehicle).HasMissedCheckpoint, Is.True);
            Pass(7);
            Assert.That(race.CountsOf(vehicle).CheckpointsMissed, Is.EqualTo(1));
        }

        [Test]
        public void Every_Player_gets_an_Award_when_the_Race_is_over_and_Bots_get_none()
        {
            var bot = TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            RunIntoEachOther(speed: 20f);
            Finish(vehicle);
            Assert.That(race.AwardOf(vehicle), Is.Null, "the others are still on the way");
            EndRace(vehicle);
            Assert.That(new[] { vehicle, other }.Select(each => race.AwardOf(each)?.Award), Has.None.Null.And.None.EqualTo(Award.None));
            Assert.That(race.AwardOf(bot), Is.Null);
        }

        [Test]
        public void In_a_Cup_the_Races_before_count_too()
        {
            var late = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            race.Enter(late, playerNumber: 3, entrant: new CupEntrant("c", 5, 8, new AwardCounts { PowerUpsUsed = 30 }));
            TestScene.StartRace(race);
            Assert.That(late.GetComponent<PowerUps>().TryCollect(PowerUp.Shield), Is.True);
            TestScene.Simulate(0.5f, (late, new VehicleInput { UsePowerUp = true }));
            EndRace(vehicle);
            Assert.That(race.AwardOf(late), Is.EqualTo(new GivenAward(Award.Collector, 31)));
        }

        /// <summary>Head-on and equally fast.</summary>
        void RunIntoEachOther(float speed)
        {
            const float metresApart = 8f;
            TestScene.PlaceOnRoad(track, vehicle, 30f);
            TestScene.PlaceOnRoad(track, other, 30f + metresApart, turnedBy: 180f);
            foreach (var each in new[] { vehicle, other })
            {
                each.IsHeld = false;
                each.GetComponent<Rigidbody>().linearVelocity = each.transform.forward * speed;
            }
            TestScene.Simulate(metresApart / speed / 2f + 0.2f, (vehicle, default), (other, default));
        }

        void CrashIntoBlock(float speed)
        {
            var pose = track.PoseAt(45f, 0f);
            var block = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Concrete Block.prefab"));
            TestScene.Place(block.transform, pose.position + Vector3.up * block.transform.position.y, pose.rotation.eulerAngles.y);
            TestScene.Place(other, track.PoseAt(100f, 0f).position + Vector3.up * TestScene.RideHeight, 0f);
            TestScene.PlaceOnRoad(track, vehicle, 40f);
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * speed;
            TestScene.Simulate(5f / speed, (vehicle, default));
        }

        void Rest(Vehicle resting, float metres, float beside)
        {
            var pose = track.PoseAt(metres, beside);
            TestScene.Place(resting, pose.position + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y);
            for (var i = 0; i < SecondsAtRest / TestScene.DeltaTime; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (resting, new VehicleInput { Handbrake = true }));
                race.Step(TestScene.DeltaTime);
            }
        }

        void Pass(int checkpoint)
        {
            var place = track.Checkpoints[checkpoint];
            foreach (var (metres, above) in new[] { (-1f, 50f), (-1f, 0.75f), (1f, 0.75f) })
            {
                TestScene.Place(vehicle, place.Position + place.Forward * metres + Vector3.up * above, 0f);
                race.Step(0.0001f);
            }
        }

        /// <summary>Along the middle of the road, in no time.</summary>
        void Finish(Vehicle finishing)
        {
            for (var i = -1; !race.ProgressOf(finishing).HasFinished; i++)
            {
                Assert.That(i, Is.LessThan(track.CentreLine.Count + 20));
                TestScene.PlaceOnRoad(track, finishing, (i + track.CentreLine.Count) % track.CentreLine.Count);
                race.Step(0.0001f);
            }
        }

        void EndRace(Vehicle winner)
        {
            if (!race.ProgressOf(winner).HasFinished) Finish(winner);
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
        }
    }
}
