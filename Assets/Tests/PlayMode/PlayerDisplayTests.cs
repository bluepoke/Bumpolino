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
            TestSetup.Reset();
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
            var paint = look.Find("Body").GetComponent<Renderer>().sharedMaterial;
            Assert.That(paint.GetTexture("_SymbolMap"), Is.SameAs(marker.Symbol));
            Assert.That((Color32)paint.color, Is.EqualTo((Color32)marker.Colour));
        }

        [UnityTest]
        public IEnumerator Every_display_shows_the_Player_Marker_of_its_Vehicle()
        {
            for (var i = 0; i < LocalPlayers.MostPlayers; i++) TestScene.Join();
            yield return null;
            yield return null;

            var vehicles = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            Assert.That(vehicles.Select(MarkerOf).Distinct().Count(), Is.EqualTo(LocalPlayers.MostPlayers));
            Assert.That(ShownIn("player"), Is.EqualTo(vehicles.Select(LookOf)));
        }

        [UnityTest]
        public IEnumerator A_display_shows_the_Power_Up_that_its_Vehicle_carries(
            [Values(PowerUp.Turbo, PowerUp.OilSlick, PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.BoxingGlove, PowerUp.Magnet, PowerUp.BeeSwarm, PowerUp.ScareHorn, PowerUp.Swap)] PowerUp carried)
        {
            TestScene.LeaveOutPowerUpCrates();
            var vehicle = TestScene.Join();
            TestScene.Join();
            yield return null;
            Assert.That(Slots(), Is.EqualTo(new Texture2D[] { null, null }));

            vehicle.GetComponent<PowerUps>().TryCollect(carried);
            yield return null;
            yield return null;
            Assert.That(Slots().Select(symbol => symbol ? symbol.name.Replace(" ", "") : "").ToArray(), Is.EqualTo(new[] { carried.ToString(), "" }));

            Texture2D[] Slots() => TestScene.Screen.Query("power-up").ToList().Select(slot => slot.resolvedStyle.backgroundImage.texture).ToArray();
        }

        [UnityTest]
        public IEnumerator Names_are_above_the_Vehicles_at_every_distance_and_cover_nothing([Values] bool isFullTrackView)
        {
            TestScene.LeaveOutPowerUpCrates();
            race.HasRefuelling = true;
            var vehicles = new[] { TestScene.Join("Maximilianos"), TestScene.Join(), TestScene.Join("Anna") };
            race.Enter(Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab")));
            for (var i = 0; i < 3; i++) TestScene.PlaceOnRoad(track, vehicles[i], 10f + 12f * i);
            yield return null;
            zoom.enabled = false;
            if (isFullTrackView) view.transform.SetPositionAndRotation(zoom.FullTrackView.position, zoom.FullTrackView.rotation);
            for (var i = 0; i < 4; i++) yield return null;

            var tags = TestScene.Screen.Query("name-tag").ToList();
            Assert.That(tags.Select(TextOf), Is.EquivalentTo(new[] { "Maximilianos", "Anna" }), "nobody without a name has one");
            vehicles[0].GetComponent<PowerUps>().TryCollect(PowerUp.Shield);
            // It gets out of the way of the symbol.
            yield return new WaitForSeconds(0.45f);
            var symbol = TestScene.Screen.Query("found-power-up").ToList().Single(found => found.visible).worldBound;
            foreach (var vehicle in new[] { vehicles[0], vehicles[2] })
            {
                var tag = tags.Single(shown => TextOf(shown) == race.PlayerNameOf(vehicle));
                var seen = view.WorldToViewportPoint(vehicle.transform.position);
                var size = tag.parent.layout.size;
                Assert.That(tag.visible, Is.True);
                Assert.That(tag.Q<Label>().resolvedStyle.fontSize, Is.GreaterThanOrEqualTo(28f));
                Assert.That(tag.Q("symbol").resolvedStyle.backgroundImage.texture, Is.EqualTo(MarkerOf(vehicle).Symbol));
                Assert.That(tag.worldBound.center.x, Is.EqualTo(seen.x * size.x).Within(size.x * 0.03f));
                Assert.That(tag.worldBound.yMax, Is.LessThan((1f - seen.y) * size.y));
                Assert.That(tag.worldBound.yMax, Is.GreaterThan((1f - seen.y) * size.y - 0.25f * size.y), "but not far away");
                Assert.That(tag.worldBound.Overlaps(symbol), Is.False);
            }
            var numbers = TestScene.Screen.Query("place").ToList().Select(number => number.worldBound).ToArray();
            Assert.That(numbers.Take(1).Concat(numbers.Skip(2)).Any(number => tags.Any(tag => tag.worldBound.Overlaps(number) && tag.resolvedStyle.opacity == 1f)), Is.False);
            Assert.That(tags[0].worldBound.Overlaps(tags[1].worldBound), Is.False);

            static string TextOf(VisualElement tag) => tag.Q<Label>().text;
        }

        [UnityTest]
        public IEnumerator Eight_Vehicles_in_a_crowd_have_names_that_can_all_be_read()
        {
            for (var i = 0; i < LocalPlayers.MostPlayers; i++) TestScene.Join($"Maximilian {i}");
            for (var i = LocalPlayers.MostPlayers; i < 8; i++)
                race.Enter(Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab")), playerNumber: i + 1, playerName: $"Maximilian {i}");
            yield return null;
            zoom.enabled = false;
            view.transform.SetPositionAndRotation(zoom.FullTrackView.position, zoom.FullTrackView.rotation);
            for (var i = 0; i < 5; i++) yield return null;
            yield return new WaitForSeconds(1f);
            var tags = TestScene.Screen.Query("name-tag").ToList();
            AssertReadable();

            // All at the upper edge, below the displays.
            var highest = race.Standings.Max(vehicle => view.WorldToViewportPoint(vehicle.transform.position).y);
            for (var i = 0; i < 200 && highest < 0.95f; i++)
            {
                view.transform.position -= view.transform.up;
                highest = race.Standings.Max(vehicle => view.WorldToViewportPoint(vehicle.transform.position).y);
            }
            yield return new WaitForSeconds(1f);
            AssertReadable();

            void AssertReadable()
            {
                Assert.That(tags.Count(tag => tag.visible), Is.EqualTo(8));
                Assert.That(tags.SelectMany((tag, i) => tags.Skip(i + 1).Where(other => other.worldBound.Overlaps(tag.worldBound))), Is.Empty);
                Assert.That(tags.Min(tag => tag.worldBound.yMin), Is.GreaterThanOrEqualTo(TestScene.Screen.Q("player").worldBound.yMax));
                Assert.That(tags.Max(tag => tag.worldBound.yMax), Is.LessThanOrEqualTo(TestScene.Screen.worldBound.yMax));
            }
        }

        [UnityTest]
        public IEnumerator The_symbol_of_a_found_Power_Up_flashes_above_the_Vehicle()
        {
            TestScene.LeaveOutPowerUpCrates();
            var vehicle = TestScene.Join();
            TestScene.Join();
            yield return null;
            yield return null;
            Assert.That(Flashing(), Is.Empty);

            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Shield);
            yield return null;
            yield return null;
            var symbol = Flashing().Single();
            Assert.That(symbol.resolvedStyle.backgroundImage.texture.name, Is.EqualTo("Shield"));
            var seen = view.WorldToViewportPoint(vehicle.transform.position);
            var size = symbol.parent.layout.size;
            Assert.That(symbol.worldBound.center.x, Is.EqualTo(seen.x * size.x).Within(size.x * 0.03f));
            Assert.That(symbol.worldBound.center.y, Is.LessThan((1f - seen.y) * size.y));

            var (vanished, cameBack) = (false, false);
            for (var end = Time.time + 1.4f; Time.time < end;)
            {
                yield return null;
                if (!Flashing().Any()) vanished = true;
                else cameBack |= vanished;
            }
            Assert.That(cameBack, Is.True, "blinks");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Flashing(), Is.Empty);
            Assert.That(vehicle.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.Shield));

            IEnumerable<VisualElement> Flashing() => TestScene.Screen.Query("found-power-up").ToList().Where(symbol => symbol.visible);
        }

        [UnityTest]
        public IEnumerator Nothing_flashes_at_the_edge_for_a_Vehicle_that_is_not_in_the_picture()
        {
            TestScene.LeaveOutPowerUpCrates();
            TestScene.Join();
            var other = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            race.Enter(other);
            yield return null;
            yield return null;
            TestScene.Place(other, view.transform.position - view.transform.forward * 50f, 0f);
            other.GetComponent<PowerUps>().TryCollect(PowerUp.Shield);
            for (var i = 0; i < 3; i++)
            {
                yield return null;
                Assert.That(TestScene.Screen.Query("found-power-up").ToList().Any(symbol => symbol.visible), Is.False);
            }
            Assert.That(other.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.Shield));
        }

        [UnityTest]
        public IEnumerator The_result_list_shows_the_Player_Markers_in_the_order_of_the_positions()
        {
            var first = TestScene.Join();
            var second = TestScene.Join();
            LetWin(second);
            yield return null;
            yield return null;

            Assert.That(ShownIn("result"), Is.EqualTo(new[] { second, first }.Select(LookOf)));
        }

        [UnityTest]
        public IEnumerator Eight_results_fit_on_the_screen([Values(16f / 9f, 4f / 3f)] float screenShape, [Values] bool isCup)
        {
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions(), isCup ? new Cup(new[] { "RaceCircuit", "City" }, 1) : null);
            UseScreen(screenShape);
            var winner = TestScene.Join("Maximilianos");
            for (var i = 1; i < 8; i++)
                race.Enter(Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab")), playerNumber: i + 1, playerName: i % 2 == 0 ? "Maximilianos" : "WWWWWWWWWWWW");
            LetWin(winner);
            for (var i = 0; i < 3; i++) yield return null;

            var rows = TestScene.Screen.Query("result").ToList().Concat(TestScene.Screen.Query("standing").ToList()).Select(row => row.worldBound).ToArray();
            Assert.That(rows.Length, Is.EqualTo(isCup ? 16 : 8));
            foreach (var row in rows)
            {
                Assert.That(row.height, Is.GreaterThan(40f), "readable");
                Assert.That(Mathf.Min(row.xMin, row.yMin), Is.GreaterThanOrEqualTo(0f));
                Assert.That(row.xMax, Is.LessThanOrEqualTo(Lines * screenShape));
                Assert.That(row.yMax, Is.LessThanOrEqualTo(Lines));
                Assert.That(rows.Any(other => other != row && other.Overlaps(row)), Is.False);
            }
            foreach (var name in TestScene.Screen.Q("results").Query<Label>("name").ToList())
            {
                Assert.That(WidthOf(name), Is.LessThanOrEqualTo(name.contentRect.width + 1f), $"{name.text} fits");
                Assert.That(name.resolvedStyle.fontSize, Is.GreaterThanOrEqualTo(name.text.StartsWith("W") ? 20f : 28f));
            }
        }

        [UnityTest]
        public IEnumerator Four_displays_fit_and_cover_neither_the_Full_Track_View_nor_the_road_ahead([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape, [Values("Finished!", "Runde 9/9")] string widest)
        {
            UseScreen(screenShape);
            race.HasRefuelling = true;
            var vehicles = Enumerable.Range(0, LocalPlayers.MostPlayers).Select(_ => TestScene.Join()).ToArray();
            for (var i = 0; i < 3; i++) yield return null;
            // The widest text there is in each language.
            RaceDisplayStops();
            foreach (var lap in TestScene.Screen.Query<Label>("lap").ToList()) lap.text = widest;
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

            foreach (var text in TestScene.Screen.Query("player").Descendents<Label>().ToList())
                Assert.That(text.contentRect.width, Is.GreaterThanOrEqualTo(text.MeasureTextSize(text.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x - 1f), $"{text.text} is not squeezed");
            foreach (var slot in TestScene.Screen.Query("power-up").ToList())
                Assert.That(slot.worldBound.width, Is.GreaterThan(35f), "nor is the Power-Up");

            var all = zoom.FullTrackView;
            view.transform.SetPositionAndRotation(all.position, all.rotation);
            AssertFree(Road(0, track.CentreLine.Count), "in the Full Track View");

            for (var point = 0; point < track.CentreLine.Count; point += 30)
            {
                for (var i = 0; i < vehicles.Length; i++)
                    TestScene.Place(vehicles[i], track.CentreLine[(point + 8 * i) % track.CentreLine.Count] + Vector3.up * 0.75f, heading: 0f);
                for (var i = 0; i < 240; i++) zoom.Follow(TestScene.DeltaTime);
                AssertFree(vehicles.Select(vehicle => vehicle.transform.position), $"with Vehicles at {point}");
                AssertFree(Road(point, 25), $"ahead of {point}");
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

        static float WidthOf(Label text) =>
            text.MeasureTextSize(text.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;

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

        /// <summary>So that a test can say what is shown.</summary>
        static void RaceDisplayStops() => Object.FindAnyObjectByType<RaceDisplay>().enabled = false;

        /// <summary>Carries it to the finish. The others don't get there in time.</summary>
        void LetWin(Vehicle vehicle)
        {
            TestScene.StartRace(race);
            for (var i = -1; i <= 5 * track.CentreLine.Count + 1; i++)
            {
                vehicle.GetComponent<Rigidbody>().position = track.CentreLine[(i + track.CentreLine.Count) % track.CentreLine.Count] + Vector3.up * 0.75f;
                race.Step(0.0001f);
            }
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
        }

        static (Texture2D symbol, Color colour) LookOf(Vehicle vehicle) => (MarkerOf(vehicle).Symbol, MarkerOf(vehicle).Colour);

        [UnityTest]
        public IEnumerator Every_Driver_wears_a_helmet_and_overalls_in_the_colour_of_the_Vehicle()
        {
            yield return null;
            foreach (var vehicle in new[] { TestScene.Join(), TestScene.Join() })
            {
                var driver = vehicle.transform.Find("Look/Driver");
                foreach (var piece in new[] { "Head/Helmet", "Body", "Arm/Sleeve", "Right Leg/Trouser" })
                {
                    var properties = new MaterialPropertyBlock();
                    driver.Find(piece).GetComponent<Renderer>().GetPropertyBlock(properties, 0);
                    Assert.That((properties.GetColor("_BaseColor") - MarkerOf(vehicle).Colour).maxColorComponent, Is.EqualTo(0f).Within(0.01f), piece);
                }
            }
        }

        static PlayerMarker MarkerOf(Vehicle vehicle) => vehicle.GetComponent<MarkerBearer>().Marker;

        static (Texture2D symbol, Color colour)[] ShownIn(string kind) => TestScene.Screen.Query(kind).ToList()
            .Select(row => row.Q("symbol").resolvedStyle)
            .Select(style => (style.backgroundImage.texture, style.backgroundColor)).ToArray();
    }
}
