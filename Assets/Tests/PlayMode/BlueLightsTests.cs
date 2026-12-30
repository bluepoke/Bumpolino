using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The blue lights of the fire engine, which flash during a Turbo.</summary>
    public class BlueLightsTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Vehicle vehicle;

        // How brightly each side shines, frame by frame.
        readonly List<float> left = new List<float>();
        readonly List<float> right = new List<float>();

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            var race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            vehicle.Model = TestScene.ModelNamed("Fire Engine");
            TestScene.StartRace(race);
            // It would decide about the fuel again.
            race.enabled = false;
            TestScene.PlaceOnRoad(race.Track, vehicle, 20f);
            Time.captureDeltaTime = TestScene.DeltaTime;
            yield return Drive(0.5f);
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator They_flash_only_during_a_Turbo()
        {
            yield return Drive(1f, FullThrottle);
            var unlit = left.Max();
            Assert.That(right.Max(), Is.EqualTo(unlit));
            yield return UseTurbo();
            foreach (var side in new[] { left, right }) Assert.That(side.Max(), Is.GreaterThan(5f * unlit));
            yield return Drive(1.5f, FullThrottle);
            yield return Drive(0.5f, FullThrottle);
            Assert.That(left.Concat(right).Max(), Is.EqualTo(unlit));
        }

        [UnityTest]
        public IEnumerator They_flash_slowly_and_in_turn_so_that_together_they_never_flicker()
        {
            yield return UseTurbo();
            var brightest = left.Max();
            foreach (var side in new[] { left, right })
            {
                var flashes = Enumerable.Range(1, side.Count - 1).Count(i => side[i - 1] < brightest / 2f && side[i] >= brightest / 2f);
                Assert.That(flashes, Is.InRange(1, 3), "in two seconds. More than three a second can cause seizures");
                // Swells and fades, without a hard change.
                Assert.That(Enumerable.Range(1, side.Count - 1).Max(i => Mathf.Abs(side[i] - side[i - 1])), Is.LessThan(0.1f * brightest));
            }
            var together = left.Zip(right, (one, other) => one + other).ToArray();
            Assert.That(together.Max(), Is.LessThan(1.05f * together.Min()));
        }

        [UnityTest]
        public IEnumerator The_others_have_none()
        {
            foreach (var model in TestScene.VehicleModels.Where(name => name != "Fire Engine"))
            {
                vehicle.Model = TestScene.ModelNamed(model);
                yield return null;
                Assert.That(Lights().Select(light => light.GetComponent<MeshFilter>().sharedMesh), Is.All.Null, model);
            }
        }

        /// <summary>And looks until shortly before its end.</summary>
        IEnumerator UseTurbo()
        {
            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            yield return Drive(0.1f, new VehicleInput { Throttle = 1f, UsePowerUp = true });
            yield return Drive(2f, FullThrottle);
            Assert.That(vehicle.GetComponent<PowerUps>().State.HasTurbo, Is.True);
        }

        /// <summary>On the left, on the right.</summary>
        Renderer[] Lights() => new[] { "Left", "Right" }.Select(side => vehicle.transform.Find($"Look/Blue Lights {side}").GetComponent<Renderer>()).ToArray();

        static float BrightnessOf(Renderer light)
        {
            var own = new MaterialPropertyBlock();
            light.GetPropertyBlock(own);
            return (own.isEmpty ? light.sharedMaterial.color : own.GetColor("_BaseColor")).b;
        }

        IEnumerator Drive(float seconds, VehicleInput input = default)
        {
            left.Clear();
            right.Clear();
            for (var time = 0f; time < seconds - 0.001f; time += Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, (vehicle, input));
                yield return null;
                left.Add(BrightnessOf(Lights()[0]));
                right.Add(BrightnessOf(Lights()[1]));
            }
        }
    }
}
