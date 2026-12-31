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
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Whatever a Player has to react to is seen on every Graphics Quality.</summary>
    public class GraphicsQualityTests
    {
        const int Size = 400;

        // The faint seams of soft shadows and of the ambient occlusion are not what anybody reacts to.
        const float ClearlyApart = 0.12f;

        Contest contest;
        Camera camera;

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Player_Markers_can_be_told_apart([Values(WeatherChoice.Sun, WeatherChoice.Night)] WeatherChoice weather)
        {
            yield return Load("Forest", weather);
            var vehicles = Enumerable.Range(0, 2).Select(_ => TestScene.Join()).ToArray();
            yield return AssertIsSeen(vehicles[0].transform.position, 15f, vehicles.SelectMany(vehicle => vehicle.GetComponentsInChildren<Renderer>()));
        }

        [UnityTest]
        public IEnumerator A_Vehicle_beneath_a_Bridge_shows_through()
        {
            yield return Load("BridgeTest");
            var track = (Track)contest.Venue;
            var vehicle = TestScene.Join();
            var place = track.PoseAt(track.PointOf(3), 0f);
            vehicle.PlaceAt(place.position + place.up * TestScene.RideHeight, place.rotation);
            yield return AssertIsSeen(vehicle.transform.position, 25f, vehicle.GetComponentsInChildren<Renderer>());
        }

        [UnityTest]
        public IEnumerator The_rings_of_the_Teams()
        {
            yield return Load("Stadium");
            var vehicle = TestScene.Join();
            TestScene.Join();
            yield return null;
            yield return null;
            yield return AssertIsSeen(vehicle.transform.position, 20f, Object.FindAnyObjectByType<TeamRings>().GetComponentsInChildren<Renderer>());
        }

        [UnityTest]
        public IEnumerator Obstacles([Values(WeatherChoice.Sun, WeatherChoice.Night, WeatherChoice.Rain)] WeatherChoice weather)
        {
            yield return Load("Forest", weather);
            var obstacle = GameObject.Find("Obstacles").GetComponentsInChildren<MeshRenderer>().First(part => part.enabled);
            yield return AssertIsSeen(obstacle.bounds.center, 15f, new[] { obstacle });
        }

        [UnityTest]
        public IEnumerator Puddles_and_the_rain()
        {
            yield return Load("RaceCircuit", WeatherChoice.Rain);
            var puddles = Resources.FindObjectsOfTypeAll<MeshRenderer>().Where(part => part.sharedMaterial && part.sharedMaterial.shader.name == "Bumpolino/Puddle" && part.gameObject.scene.isLoaded).ToArray();
            yield return AssertIsSeen(puddles[0].bounds.center, 20f, puddles);
            yield return AssertIsSeen(puddles[0].bounds.center, 20f, new[] { Object.FindAnyObjectByType<WeatherLook>().GetComponent<Renderer>() });
        }

        [UnityTest]
        public IEnumerator An_Oil_Slick([Values(WeatherChoice.Sun, WeatherChoice.Night, WeatherChoice.Rain)] WeatherChoice weather)
        {
            yield return Load("Forest", weather);
            var slick = Object.Instantiate(AssetDatabase.LoadAssetAtPath<OilSlick>("Assets/Prefabs/Oil Slick.prefab"), OnTheRoad, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            yield return AssertIsSeen(slick.transform.position, 15f, slick.GetComponents<Renderer>());
        }

        [UnityTest]
        public IEnumerator The_shadow_of_a_tomato([Values(WeatherChoice.Sun, WeatherChoice.Night, WeatherChoice.Rain)] WeatherChoice weather)
        {
            yield return Load("Forest", weather);
            var vehicle = TestScene.Join();
            TestScene.StartRace(contest);
            contest.enabled = false;
            var tomato = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Tomato>("Assets/Prefabs/Tomato.prefab"), OnTheRoad, Quaternion.identity);
            tomato.Accept((float)contest.SecondsSinceGreen - 0.5f, contest.MarkerOf(vehicle));
            yield return AssertIsSeen(tomato.transform.position, 15f, new[] { tomato.transform.Find("Shadow").GetComponent<Renderer>() });
        }

        [UnityTest]
        public IEnumerator A_Landing_Mark([Values(WeatherChoice.Sun, WeatherChoice.Night, WeatherChoice.Rain)] WeatherChoice weather)
        {
            yield return Load("PirateHarbour", weather);
            TestScene.Join();
            TestScene.StartRace(contest);
            var marks = Object.FindObjectsByType<LandingMark>();
            LandingMark seen = null;
            for (var seconds = 0f; !seen; seconds += 0.1f)
            {
                Assert.That(seconds, Is.LessThan(20f));
                contest.Step(0.1f);
                yield return null;
                seen = marks.FirstOrDefault(mark => mark.Near is > 0.4f and < 0.8f);
            }
            yield return AssertIsSeen(seen.transform.position, 15f, seen.GetComponents<Renderer>());
        }

        Vector3 OnTheRoad => ((Track)contest.Venue).PoseAt(60f, 0f).position;

        IEnumerator Load(string scene, WeatherChoice weather = WeatherChoice.Sun)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Nothing is drawn without a graphics card.");
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions { Track = scene, Weather = weather });
            yield return TestScene.Load(scene, withObstacles: true);
            contest = Object.FindAnyObjectByType<Contest>();
            yield return null;
            yield return null;
            camera = Camera.main;
            foreach (var part in camera.GetComponents<MonoBehaviour>()) if (part is SharedZoom or FinishView) part.enabled = false;
        }

        /// <summary>It stands out from its surroundings as clearly as on High. A hard shadow covers less of the picture than a soft one.</summary>
        IEnumerator AssertIsSeen(Vector3 place, float metresAway, IEnumerable<Renderer> things)
        {
            var parts = things.ToArray();
            // Nothing moves on, so that only the things themselves make a difference.
            Time.timeScale = 0f;
            camera.targetTexture = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.transform.position = place + Quaternion.Euler(65f, 20f, 0f) * Vector3.back * metresAway;
            camera.transform.LookAt(place);

            var (pixels, contrast) = (0, 0f);
            foreach (var quality in new[] { GraphicsQuality.High, GraphicsQuality.Medium, GraphicsQuality.Low })
            {
                GraphicsLevels.Set(new GameOptions { GraphicsQuality = quality });
                yield return Picture();
                var with = picture;
                foreach (var part in parts) part.forceRenderingOff = true;
                yield return Picture();
                foreach (var part in parts) part.forceRenderingOff = false;
                var apart = with.Zip(picture, (one, other) => ((Vector4)(one - other)).magnitude).Where(difference => difference > ClearlyApart).ToArray();
                Assert.That(apart, Has.Length.GreaterThan(100), $"{quality}");
                TestContext.WriteLine($"{quality}: {apart.Length} pixels, {apart.Average():F3} apart");
                if (quality == GraphicsQuality.High) (pixels, contrast) = (apart.Length, apart.Average());
                Assert.That(apart.Length, Is.GreaterThan(pixels * 0.6f), $"{quality}");
                Assert.That(apart.Average(), Is.GreaterThan(contrast * 0.8f), $"{quality}");
            }
            Time.timeScale = 1f;
        }

        Color[] picture;

        IEnumerator Picture()
        {
            for (var frame = 0; frame < 3; frame++) yield return null;
            var copy = new Texture2D(Size, Size);
            RenderTexture.active = camera.targetTexture;
            copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = null;
            picture = copy.GetPixels();
            Object.Destroy(copy);
        }
    }
}
