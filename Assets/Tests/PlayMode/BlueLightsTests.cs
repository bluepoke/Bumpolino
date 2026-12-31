using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The blue lights of the fire engine.</summary>
    public class BlueLightsTests
    {
        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            vehicle = TestScene.Join();
            vehicle.Model = TestScene.ModelNamed("Fire Engine");
            Time.captureDeltaTime = 0.05f;
            yield return null;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator They_always_flash_in_turn_but_not_so_fast_that_it_harms_anybody()
        {
            const float seconds = 8f;
            var flashes = new int[2];
            var wasLit = Lights().Select(IsLit).ToArray();
            for (var start = Time.time; Time.time < start + seconds;)
            {
                yield return null;
                var isLit = Lights().Select(IsLit).ToArray();
                Assert.That(isLit.Count(lit => lit), Is.EqualTo(1), "always one of them");
                for (var i = 0; i < 2; i++)
                    if (isLit[i] && !wasLit[i]) flashes[i]++;
                wasLit = isLit;
            }
            Assert.That(flashes, Has.All.GreaterThanOrEqualTo(4), "noticed");
            // More than three a second can cause seizures.
            Assert.That(flashes.Sum() / seconds, Is.LessThanOrEqualTo(3f));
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

        /// <summary>On the left, on the right.</summary>
        Renderer[] Lights() => new[] { "Left", "Right" }.Select(side => vehicle.transform.Find($"Look/Blue Lights {side}").GetComponent<Renderer>()).ToArray();

        // Brighter than white, also in the shadow.
        static bool IsLit(Renderer light) => light.sharedMaterial.shader.name.EndsWith("/Unlit") && light.sharedMaterial.color.b > 1f;
    }
}
