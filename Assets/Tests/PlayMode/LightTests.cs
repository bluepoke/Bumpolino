using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Sun and shadows on the race circuit.</summary>
    public class LightTests
    {
        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator The_sun_is_low_and_casts_soft_shadows()
        {
            yield return TestScene.Load("RaceCircuit");
            var sun = Object.FindObjectsByType<Light>().Single(light => light.type == LightType.Directional);
            var height = -Mathf.Asin(sun.transform.forward.y) * Mathf.Rad2Deg;
            Assert.That(height, Is.InRange(20f, 35f), "degrees above the horizon");
            Assert.That(sun.shadows, Is.EqualTo(LightShadows.Soft));
        }

        [UnityTest]
        public IEnumerator Shadows_and_ambient_occlusion_reach_the_whole_track_from_the_farthest_view()
        {
            yield return TestScene.Load("RaceCircuit");
            var camera = Camera.main;
            var view = camera.GetComponent<SharedZoom>().FullTrackView;
            var farthest = Object.FindAnyObjectByType<Track>().CentreLine.Max(point => Vector3.Dot(point - view.position, view.forward));
            TestContext.WriteLine($"{farthest:F0} m");
            Assert.That(UniversalRenderPipeline.asset.shadowDistance, Is.GreaterThan(farthest));

            // The volume profile counts, not the settings of the renderer feature.
            var profile = GraphicsSettings.GetRenderPipelineSettings<URPDefaultVolumeProfileSettings>().volumeProfile;
            Assert.That(profile.TryGet<ScreenSpaceAmbientOcclusionVolumeOverride>(out var occlusion));
            Assert.That(occlusion.IsActive());
            Assert.That(occlusion.falloffDistance, Is.GreaterThan(farthest));
        }
    }
}
