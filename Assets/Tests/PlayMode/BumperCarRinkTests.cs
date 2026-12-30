using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What only the bumper car rink has, faster than real time.</summary>
    public class BumperCarRinkTests
    {
        readonly List<Sound> heard = new List<Sound>();
        Derby derby;
        Arena arena;
        Spectators spectators;

        [UnitySetUp]
        public IEnumerator LoadRink()
        {
            yield return TestScene.Load("BumperCarRink", withObstacles: true);
            TestScene.LeaveOutPowerUpCrates();
            derby = Object.FindAnyObjectByType<Derby>();
            arena = Object.FindAnyObjectByType<Arena>();
            spectators = Object.FindAnyObjectByType<Spectators>();
            derby.enabled = false;
            Time.captureDeltaTime = 0.05f;
            heard.Clear();
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, _) => heard.Add(sound);
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [Test]
        public void The_edge_throws_every_Vehicle_Model_back_a_little_and_ejects_nobody([ValueSource(typeof(TestScene), nameof(TestScene.VehicleModels))] string model)
        {
            var vehicle = Join(model);
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.StartRace(derby);
            foreach (var speed in new[] { 10f, 20f, 40f })
            {
                TestScene.Place(vehicle, arena.Middle + new Vector3(0f, TestScene.RideHeight, arena.Size.y / 2f - 6f), 0f);
                body.linearVelocity = Vector3.forward * speed;
                var fastestBack = 0f;
                for (var step = 0; step < 60; step++)
                {
                    TestScene.Simulate(TestScene.DeltaTime, (vehicle, default));
                    fastestBack = Mathf.Max(fastestBack, -body.linearVelocity.z);
                    Assert.That(vehicle.GetComponent<Ejection>().State.IsDriverOut, Is.False, $"at {speed} m/s");
                }
                Assert.That(fastestBack / speed, Is.InRange(0.15f, 0.6f), $"at {speed} m/s");
            }
            Assert.That(vehicle.GetComponent<BumpCounter>().BumpsTaken, Is.Zero);
        }

        [Test]
        public void There_is_nothing_on_it_that_a_Vehicle_could_run_into()
        {
            var inTheWay = Object.FindObjectsByType<Collider>().Where(one => !one.isTrigger && arena.RoomAt(one.bounds.center) > 0f && one.bounds.max.y > 0.1f);
            Assert.That(inTheWay.Select(one => one.name), Is.Empty);
        }

        [Test]
        public void Spectators_stand_behind_the_edge_on_all_sides()
        {
            Assert.That(spectators.Places.Select(arena.RoomAt), Has.All.LessThan(-1f));
            var beside = arena.Size / 2f;
            foreach (var isThere in new System.Func<Vector3, bool>[] { place => place.x > beside.x, place => place.x < -beside.x, place => place.z > beside.y, place => place.z < -beside.y })
                Assert.That(spectators.Places.Count(place => isThere(place - arena.Middle)), Is.GreaterThan(30));
        }

        [UnityTest]
        public IEnumerator Spectators_cheer_at_a_Bump_and_more_at_a_Crash()
        {
            var (vehicle, other) = (Join("Buggy"), Join("Buggy"));
            TestScene.StartRace(derby);
            yield return null;
            Assert.That(spectators.Cheering, Is.Zero, "nothing has happened yet");

            yield return RunIntoEachOther(vehicle, other, speed: 7f);
            Assert.That(heard, Has.Some.EqualTo(Sound.Cheer).And.None.EqualTo(Sound.LoudCheer));
            var atBump = spectators.Cheering;
            Assert.That(atBump, Is.GreaterThan(0.2f));
            yield return Wait(3f, vehicle, other);
            Assert.That(spectators.Cheering, Is.Zero, "it is over");

            yield return RunIntoEachOther(vehicle, other, speed: 20f);
            Assert.That(heard, Has.Some.EqualTo(Sound.LoudCheer));
            Assert.That(spectators.Cheering, Is.GreaterThan(atBump));
        }

        [UnityTest]
        public IEnumerator The_horn_sounds_when_the_Derby_starts_and_when_it_ends()
        {
            Join("Buggy");
            Join("Mini");
            yield return null;
            Assert.That(Horns(), Is.Zero);
            TestScene.StartRace(derby);
            yield return null;
            yield return null;
            Assert.That(Horns(), Is.EqualTo(1), "starts");
            yield return Wait(1f);
            for (var i = 0; i < 2000 && derby.Clock.Phase != RacePhase.Over; i++) derby.Step(0.5f);
            yield return null;
            yield return null;
            Assert.That(derby.Clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(Horns(), Is.EqualTo(2), "ends");
        }

        int Horns() => heard.Count(sound => sound == Sound.FunfairHorn);

        static Vehicle Join(string model)
        {
            var vehicle = TestScene.Join();
            vehicle.Model = AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset");
            Assert.That(vehicle.Model, Is.Not.Null);
            return vehicle;
        }

        /// <summary>Head on, in the middle, each at this speed.</summary>
        IEnumerator RunIntoEachOther(Vehicle vehicle, Vehicle other, float speed)
        {
            foreach (var (one, side, heading) in new[] { (vehicle, Vector3.back, 0f), (other, Vector3.forward, 180f) })
            {
                TestScene.Place(one, arena.Middle + side * 5f + Vector3.up * TestScene.RideHeight, heading);
                one.GetComponent<Rigidbody>().linearVelocity = side * -speed;
            }
            for (var i = 0; i < 12; i++)
            {
                TestScene.Simulate(Time.captureDeltaTime, (vehicle, default), (other, default));
                yield return null;
            }
        }

        static IEnumerator Wait(float seconds, params Vehicle[] vehicles)
        {
            for (; seconds > 0f; seconds -= Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, vehicles.Select(vehicle => (vehicle, default(VehicleInput))).ToArray());
                yield return null;
            }
        }
    }
}
