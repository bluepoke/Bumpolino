using System.Collections;
using System.Collections.Generic;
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
    /// <summary>What the night changes on every Track and in every Arena, and what it does not.</summary>
    [TestFixture("RaceCircuit"), TestFixture("City"), TestFixture("Desert"), TestFixture("Beach"), TestFixture("Mountains"), TestFixture("Forest"), TestFixture("PirateHarbour"),
     TestFixture("Scrapyard"), TestFixture("BumperCarRink"), TestFixture("Stadium")]
    public class NightTests
    {
        const int Width = 1920;
        const int Height = 1080;

        readonly string scene;
        Contest contest;

        public NightTests(string scene) => this.scene = scene;

        [TearDown]
        public void Restore()
        {
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        /// <summary>As it is when it was set in the menu.</summary>
        IEnumerator Load(WeatherChoice weather)
        {
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions { Track = scene, Weather = weather });
            yield return TestScene.Load(scene, withObstacles: true);
            contest = Object.FindAnyObjectByType<Contest>();
            yield return null;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator The_moon_shines_instead_of_the_sun_and_lamps_are_lit_until_it_is_day_again()
        {
            yield return Load(WeatherChoice.Sun);
            var day = Sun.intensity;
            Assert.That(Lamps, Is.Empty);

            yield return Load(WeatherChoice.Night);
            Assert.That(contest.Venue.Weather, Is.EqualTo(Weather.Night));
            Assert.That(Sun.intensity, Is.InRange(day * 0.2f, day * 0.8f), "bright, but not like the sun");
            Assert.That(Sun.color.b, Is.GreaterThan(Sun.color.r));
            Assert.That(Object.FindAnyObjectByType<WeatherLook>().IsRaining, Is.False);
            Assert.That(Lamps.Count(), Is.GreaterThanOrEqualTo(3), "lights of its own");

            contest.Venue.Weather = Weather.Sun;
            Assert.That(Sun.intensity, Is.EqualTo(day));
            Assert.That(Lamps, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Every_Vehicle_has_headlights_also_that_of_a_Bot_or_of_another_PC()
        {
            yield return Load(WeatherChoice.Night);
            var vehicles = new[] { TestScene.Join(), TestScene.JoinFromElsewhere(contest) };
            var bots = Object.FindAnyObjectByType<Bots>();
            bots.enabled = true;
            bots.TakePlaces(1);
            yield return null;
            Assert.That(contest.Standings.Count, Is.EqualTo(3));
            Assert.That(vehicles, Is.SubsetOf(contest.Standings));
            foreach (var vehicle in contest.Standings)
            {
                var light = HeadlightsOf(vehicle).Single();
                Assert.That(light.type, Is.EqualTo(LightType.Spot));
                Assert.That(Vector3.Angle(light.transform.forward, vehicle.transform.forward), Is.LessThan(30f));
            }

            contest.Venue.Weather = Weather.Sun;
            Assert.That(contest.Standings.SelectMany(HeadlightsOf), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Driving_is_exactly_as_in_the_sun()
        {
            yield return Load(WeatherChoice.Sun);
            var puddles = contest.Venue.Puddles.ToArray();
            var grip = contest.Venue.Grip;
            var byDay = Drive();
            yield return Load(WeatherChoice.Night);
            Assert.That(contest.Venue.Grip, Is.EqualTo(grip));
            Assert.That(contest.Venue.Puddles.Count, Is.EqualTo(puddles.Length));
            var atNight = Drive();
            // It may have come back from the edge of an Arena.
            Assert.That(atNight.Max(place => Vector3.Distance(place, atNight[0])), Is.GreaterThan(15f), "it has driven");
            // The way over the hill of the scrapyard comes out in two ways that are a few centimetres apart, by day as well.
            for (var i = 0; i < byDay.Length; i++) Assert.That(Vector3.Distance(atNight[i], byDay[i]), Is.LessThan(scene == "Scrapyard" ? 0.1f : 0.01f), $"after {i} s");
        }

        [UnityTest]
        public IEnumerator The_ground_and_all_Player_Markers_stay_recognisable_from_afar_without_any_lamp()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Nothing is drawn without a graphics card.");
            yield return Load(WeatherChoice.Night);
            // Two rows across the start, so that all of them are in the picture.
            for (var i = 0; i < Contest.StartPlaces; i++) TestScene.JoinFromElsewhere(contest);
            yield return null;
            foreach (var lamp in Object.FindObjectsByType<Light>().Where(light => light.type != LightType.Directional)) lamp.gameObject.SetActive(false);

            yield return Picture();
            var (groundAtNight, markersAtNight) = (GroundBrightness(), Markers());
            contest.Venue.Weather = Weather.Sun;
            yield return Picture();
            var (groundByDay, markersByDay) = (GroundBrightness(), Markers());

            TestContext.WriteLine($"ground {groundAtNight:F2}, by day {groundByDay:F2}; closest Player Markers {Closest(markersAtNight):F2}, by day {Closest(markersByDay):F2}");
            Assert.That(groundAtNight, Is.InRange(0.12f, groundByDay * 0.8f), "dark, but not black");
            Assert.That(Closest(markersAtNight), Is.GreaterThan(Closest(markersByDay) * 0.5f));
        }

        Texture2D picture;

        IEnumerator Picture()
        {
            var camera = Camera.main;
            foreach (var part in camera.GetComponents<MonoBehaviour>()) if (part is SharedZoom or FinishView) part.enabled = false;
            var screen = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = screen;
            var view = camera.GetComponent<SharedZoom>().FullTrackView;
            camera.transform.SetPositionAndRotation(view.position, view.rotation);
            for (var frame = 0; frame < 3; frame++) yield return null;
            picture = new Texture2D(Width, Height);
            RenderTexture.active = screen;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
        }

        /// <summary>Of the darker places where Vehicles drive, from 0 to 1.</summary>
        float GroundBrightness()
        {
            var places = contest.Venue is Track track
                ? track.CentreLine.ToArray()
                : Enumerable.Range(0, 200).Select(_ => contest.Venue.RandomPlace(3f)).Where(place => place != null).Select(place => place.Value.position).ToArray();
            var brightness = places.Select(place => PixelAt(place).grayscale).OrderBy(grey => grey).ToArray();
            return brightness[brightness.Length / 10];
        }

        /// <summary>The colour that is seen of each Vehicle from afar.</summary>
        Color[] Markers() => contest.Standings.OrderBy(vehicle => contest.MarkerOf(vehicle)).Select(vehicle => PixelAt(vehicle.transform.TransformPoint(new Vector3(0.65f, 0.4f, 1.4f)))).ToArray();

        Color PixelAt(Vector3 place)
        {
            var pixel = Camera.main.WorldToScreenPoint(place);
            return picture.GetPixel(Mathf.RoundToInt(pixel.x), Mathf.RoundToInt(pixel.y));
        }

        static float Closest(IReadOnlyList<Color> colours) =>
            (from a in Enumerable.Range(0, colours.Count) from b in Enumerable.Range(0, a) select ((Vector4)(colours[a] - colours[b])).magnitude).Min();

        /// <returns>Where it is after each second.</returns>
        Vector3[] Drive()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(contest);
            return Enumerable.Range(0, 5).Select(second =>
            {
                TestScene.Simulate(1f, (vehicle, new VehicleInput { Throttle = 1f, Steer = second % 2 == 0 ? 0.3f : -0.3f }));
                return vehicle.transform.position;
            }).ToArray();
        }

        static Light Sun => Object.FindObjectsByType<Light>().Single(light => light.type == LightType.Directional);

        /// <summary>All that are lit, except for headlights.</summary>
        static IEnumerable<Light> Lamps => Object.FindObjectsByType<Light>().Where(light => light.isActiveAndEnabled && light.type != LightType.Directional && !light.GetComponentInParent<Vehicle>());

        static IEnumerable<Light> HeadlightsOf(Vehicle vehicle) => vehicle.GetComponentsInChildren<Light>().Where(light => light.isActiveAndEnabled);
    }
}
