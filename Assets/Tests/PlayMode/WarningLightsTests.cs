using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The lamps on the roof of the moving Obstacle.</summary>
    public class WarningLightsTests
    {
        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Flash_in_turn_but_not_so_fast_that_it_harms_anybody()
        {
            yield return TestScene.Load("RaceCircuit", withObstacles: true);
            var lamps = Object.FindAnyObjectByType<MovingObstacle>().GetComponentsInChildren<Renderer>().Where(part => part.name.Contains("Warning Light")).ToArray();
            Assert.That(lamps.Length, Is.EqualTo(2));
            Time.captureDeltaTime = 0.05f;
            yield return null;

            const float seconds = 8f;
            var flashes = new int[2];
            var wasLit = lamps.Select(IsLit).ToArray();
            for (var start = Time.time; Time.time < start + seconds;)
            {
                yield return null;
                Assert.That(lamps.Count(IsLit), Is.EqualTo(1), "always one of them");
                for (var i = 0; i < 2; i++)
                {
                    if (IsLit(lamps[i]) && !wasLit[i]) flashes[i]++;
                    wasLit[i] = IsLit(lamps[i]);
                }
            }
            Assert.That(flashes, Has.All.GreaterThanOrEqualTo(4), "noticed");
            // More than three a second can cause seizures.
            Assert.That(flashes.Sum() / seconds, Is.LessThanOrEqualTo(3f));
        }

        // As bright as can be, also in the shadow.
        static bool IsLit(Renderer lamp) => lamp.sharedMaterial.shader.name.EndsWith("/Unlit") && lamp.sharedMaterial.color.grayscale > 0.7f;
    }
}
