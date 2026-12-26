using System.Collections;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The small clouds behind the Vehicles.</summary>
    public class ExhaustFumesTests
    {
        Vehicle vehicle;
        ParticleSystem puffs;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            vehicle = TestScene.Join();
            puffs = Object.FindAnyObjectByType<ExhaustFumes>().GetComponent<ParticleSystem>();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            Time.captureDeltaTime = 0.05f;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator There_are_more_when_accelerating()
        {
            yield return Drive(default, 2f);
            var idle = puffs.particleCount;
            Assert.That(idle, Is.GreaterThan(0));
            yield return Drive(new VehicleInput { Throttle = 1f }, 2f);
            Assert.That(puffs.particleCount, Is.GreaterThan(2 * idle));
        }

        [UnityTest]
        public IEnumerator There_are_none_without_fuel()
        {
            yield return Drive(default, 1f);
            // It would decide about the fuel again.
            Object.FindAnyObjectByType<Race>().enabled = false;
            vehicle.IsLimping = true;
            yield return Drive(default, 2f);
            Assert.That(puffs.particleCount, Is.Zero);
        }

        IEnumerator Drive(VehicleInput input, float seconds)
        {
            for (var time = 0f; time < seconds; time += Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, (vehicle, input));
                yield return null;
            }
        }
    }
}
