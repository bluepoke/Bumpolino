using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What comes of it when rain is chosen for a Derby.</summary>
    public class ArenaRainTests
    {
        Derby derby;
        Arena arena;

        [TearDown]
        public void Restore()
        {
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        static IEnumerator Load(string scene)
        {
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions { Track = scene, Weather = WeatherChoice.Rain });
            yield return TestScene.Load(scene);
            // Until the menu's choice has arrived.
            yield return null;
        }

        IEnumerator LoadRoundArena()
        {
            yield return Load("RoundArena");
            derby = Object.FindAnyObjectByType<Derby>();
            arena = derby.Arena;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator It_rains_in_the_round_Arena()
        {
            yield return LoadRoundArena();
            Assert.That(arena.Weather, Is.EqualTo(Weather.Rain));
            var look = Object.FindAnyObjectByType<WeatherLook>();
            Assert.That(look.IsRaining, Is.True);
            Assert.That(look.GetComponent<AudioSource>().isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator Vehicles_slide_farther_there()
        {
            yield return LoadRoundArena();
            var vehicle = TestScene.Join();
            TestScene.StartRace(derby);
            var wet = SlowedDown(vehicle);
            arena.Weather = Weather.Sun;
            var dry = SlowedDown(vehicle);
            TestContext.WriteLine($"{wet:F1} m/s instead of {dry:F1} m/s");
            Assert.That(wet / dry, Is.InRange(0.6f, 0.87f));
        }

        [UnityTest]
        public IEnumerator A_few_Puddles_lie_inside_and_nobody_starts_in_one()
        {
            yield return LoadRoundArena();
            Assert.That(arena.Puddles.Count, Is.InRange(3, 5));
            foreach (var puddle in arena.Puddles)
            {
                Assert.That(arena.IsWet(arena.MiddleOf(puddle).position), Is.True);
                Assert.That(Enumerable.Range(0, 16).Select(i => arena.RoomAt(arena.PointIn(puddle, i * Mathf.PI / 8f, 1f))), Is.All.GreaterThan(4f), "room to drive past");
            }
            for (var i = 0; i < Contest.StartPlaces; i++)
            {
                var vehicle = TestScene.Join();
                Assert.That(Enumerable.Range(0, 4).Any(wheel => arena.IsWet(vehicle.transform.TransformPoint(vehicle.WheelContactPoint(wheel)))), Is.False);
            }
            arena.Weather = Weather.Sun;
            Assert.That(arena.Puddles, Is.Empty);
        }

        [UnityTest]
        public IEnumerator It_never_rains_on_the_roofed_one()
        {
            yield return Load("RectangularArena");
            Assert.That(Object.FindAnyObjectByType<Arena>().Weather, Is.EqualTo(Weather.Sun));
        }

        /// <returns>m/s that a push to the side has lost after a moment on a dry spot.</returns>
        float SlowedDown(Vehicle vehicle)
        {
            const float Push = 6f;
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.Place(vehicle, arena.Middle + Vector3.up * TestScene.RideHeight, 0f);
            TestScene.Simulate(1f, (vehicle, default));
            var right = vehicle.transform.right;
            body.linearVelocity = right * Push;
            TestScene.Simulate(0.1f, (vehicle, default));
            return Push - Vector3.Dot(body.linearVelocity, right);
        }
    }
}
