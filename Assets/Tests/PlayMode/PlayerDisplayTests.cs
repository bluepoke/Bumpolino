using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>How the Players on one PC recognise themselves on the screen.</summary>
    public class PlayerDisplayTests
    {
        const int Lines = 1080;

        Track track;
        Race race;
        Camera view;
        SharedZoom zoom;
        PanelSettings settings;
        RenderTexture screen;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            view = Camera.main;
            zoom = view.GetComponent<SharedZoom>();
        }

        [TearDown]
        public void RestorePhysics()
        {
            TestScene.RestorePhysics();
            Object.Destroy(settings);
            Object.Destroy(screen);
        }

        [Test]
        public void A_Vehicle_shows_the_colour_and_the_symbol_of_its_Player_Marker()
        {
            TestScene.Join();
            var look = TestScene.Join().transform.Find("Look");
            var marker = MarkerOf(look.GetComponentInParent<Vehicle>());
            Assert.That(look.Find("Symbol").GetComponent<Renderer>().sharedMaterial.mainTexture, Is.SameAs(marker.Symbol));
            foreach (var part in new[] { "Body", "Roof Plate" })
                Assert.That((Color32)look.Find(part).GetComponent<Renderer>().sharedMaterial.color, Is.EqualTo((Color32)marker.Colour));
        }

        [UnityTest]
        public IEnumerator Every_display_shows_the_Player_Marker_of_its_Vehicle()
        {
            for (var i = 0; i < LocalPlayers.MostPlayers; i++) TestScene.Join();
            yield return null;
            yield return null;

            var worn = Object.FindAnyObjectByType<LocalPlayers>().Vehicles.Select(MarkerOf).ToArray();
            Assert.That(worn.Distinct().Count(), Is.EqualTo(LocalPlayers.MostPlayers));
            Assert.That(ShownIn("player"), Is.EqualTo(worn.Select(marker => (marker.Symbol, marker.Colour))));
        }

        [UnityTest]
        public IEnumerator The_result_list_shows_the_Player_Markers_in_the_order_of_the_positions()
        {
            var first = TestScene.Join();
            var second = TestScene.Join();
            TestScene.StartRace(race);
            for (var i = -1; i <= 5 * track.CentreLine.Count + 1; i++)
            {
                second.GetComponent<Rigidbody>().position = track.CentreLine[(i + track.CentreLine.Count) % track.CentreLine.Count] + Vector3.up * 0.75f;
                race.Step(0.0001f);
            }
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            yield return null;
            yield return null;

            Assert.That(ShownIn("result"), Is.EqualTo(new[] { second, first }.Select(MarkerOf).Select(marker => (marker.Symbol, marker.Colour))));
        }

        [UnityTest]
        public IEnumerator Four_displays_fit_and_cover_neither_the_Full_Track_View_nor_the_road_ahead([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            UseScreen(screenShape);
            var vehicles = Enumerable.Range(0, LocalPlayers.MostPlayers).Select(_ => TestScene.Join()).ToArray();
            for (var i = 0; i < 3; i++) yield return null;

            var displays = TestScene.Screen.Query("player").ToList().Select(display => display.worldBound).ToArray();
            Assert.That(displays.Length, Is.EqualTo(LocalPlayers.MostPlayers));
            for (var i = 0; i < displays.Length; i++)
            {
                Assert.That(displays[i].height, Is.GreaterThan(40f), "readable");
                Assert.That(displays[i].xMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(displays[i].xMax, Is.LessThanOrEqualTo(Lines * screenShape));
                Assert.That(displays.Skip(i + 1).Any(other => other.Overlaps(displays[i])), Is.False);
            }

            view.transform.position = zoom.FullTrackView;
            AssertFree(Road(0, track.CentreLine.Count), "in the Full Track View");

            for (var point = 0; point < track.CentreLine.Count; point += 30)
            {
                for (var i = 0; i < vehicles.Length; i++)
                    TestScene.Place(vehicles[i], track.CentreLine[(point + 8 * i) % track.CentreLine.Count] + Vector3.up * 0.75f, heading: 0f);
                for (var i = 0; i < 240; i++) zoom.Follow(TestScene.DeltaTime);
                AssertFree(vehicles.Select(vehicle => vehicle.transform.position), $"with Vehicles at {point}");
                AssertFree(Road(point, track.CentreLine.Count / 4), $"ahead of {point}");
            }

            void AssertFree(IEnumerable<Vector3> places, string when)
            {
                foreach (var place in places)
                {
                    var seen = view.WorldToViewportPoint(place);
                    var onScreen = new Vector2(seen.x * Lines * screenShape, (1f - seen.y) * Lines);
                    Assert.That(displays.Any(display => display.Contains(onScreen)), Is.False, $"{place} is covered {when}");
                }
            }
        }

        IEnumerable<Vector3> Road(int from, int count) => Enumerable.Range(from, count).SelectMany(
            i => new[] { -1f, 1f }.Select(side => track.PointBeside(i % track.CentreLine.Count, side * track.RoadWidth / 2f)));

        /// <summary>Lays out the display as on a screen of this shape.</summary>
        void UseScreen(float shape)
        {
            view.aspect = shape;
            screen = new RenderTexture(Mathf.RoundToInt(Lines * shape), Lines, 0);
            var document = Object.FindAnyObjectByType<UIDocument>();
            settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = screen;
            document.panelSettings = settings;
            // Looks up its elements again.
            var display = document.GetComponent<RaceDisplay>();
            display.enabled = false;
            display.enabled = true;
        }

        static PlayerMarker MarkerOf(Vehicle vehicle) => vehicle.GetComponent<MarkerBearer>().Marker;

        static (Texture2D symbol, Color colour)[] ShownIn(string kind) => TestScene.Screen.Query(kind).ToList()
            .Select(row => row.Q("symbol").resolvedStyle)
            .Select(style => (style.backgroundImage.texture, style.backgroundColor)).ToArray();
    }
}
