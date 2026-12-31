using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The coloured lights around the roof of the ice cream van.</summary>
    public class ColouredLightsTests
    {
        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            vehicle = TestScene.Join();
            vehicle.Model = TestScene.ModelNamed("Ice Cream Van");
            Time.captureDeltaTime = 1f / 60f;
            yield return null;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Each_colour_swells_and_fades_gently_and_together_they_never_flicker()
        {
            var seen = new List<float[]>();
            for (var frame = 0; frame < 300; frame++)
            {
                yield return null;
                seen.Add(Lights().Select(BrightnessOf).ToArray());
            }
            for (var i = 0; i < 3; i++)
            {
                Assert.That(seen.Max(each => each[i]), Is.GreaterThan(2f * seen.Min(each => each[i])));
                Assert.That(Enumerable.Range(1, seen.Count - 1).Max(frame => Mathf.Abs(seen[frame][i] - seen[frame - 1][i])), Is.LessThan(0.05f), "no hard change");
            }
            var together = seen.Select(each => each.Sum()).ToArray();
            Assert.That(together.Max(), Is.LessThan(1.02f * together.Min()));
            Assert.That(Lights().Select(light => light.sharedMaterial).Distinct().Count(), Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator The_others_have_none()
        {
            foreach (var model in TestScene.VehicleModels)
            {
                vehicle.Model = TestScene.ModelNamed(model);
                yield return null;
                Assert.That(Lights().Count(light => light.GetComponent<MeshFilter>().sharedMesh), Is.EqualTo(model == "Ice Cream Van" ? 3 : 0), model);
            }
        }

        Renderer[] Lights() => new[] { "Pink", "Yellow", "Turquoise" }.Select(colour => vehicle.transform.Find($"Look/Coloured Lights {colour}").GetComponent<Renderer>()).ToArray();

        /// <summary>As a share of the colour of its material.</summary>
        static float BrightnessOf(Renderer light)
        {
            var own = new MaterialPropertyBlock();
            light.GetPropertyBlock(own);
            return own.GetColor("_BaseColor").r / light.sharedMaterial.color.r;
        }
    }
}
