using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>What the Players see of their position and their fuel right at their Vehicle.</summary>
    public class PlayerRingTests
    {
        Track track;
        Race race;

        static FuelRing[] Rings => Object.FindObjectsByType<FuelRing>();

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit", withRefuelling: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
        }

        [TearDown]
        public void RestorePhysics()
        {
            TestScene.RestorePhysics();
            Time.captureDeltaTime = 0f;
        }

        [UnityTest]
        public IEnumerator The_ring_shows_how_full_the_tank_is()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            yield return null;
            Assert.That(ShownFuel, Is.EqualTo(1f));
            var full = ShownColour;

            Carry(vehicle, metres: 2.2f * track.CentreLine.Count);
            yield return null;
            var fuel = race.ProgressOf(vehicle).Fuel;
            Assert.That(fuel, Is.InRange(0.25f, 0.5f));
            Assert.That(ShownFuel, Is.EqualTo(fuel).Within(0.001f));
            Assert.That(ShownColour, Is.Not.EqualTo(full));
        }

        [UnityTest]
        public IEnumerator The_ring_blinks_when_the_tank_is_nearly_empty()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            Carry(vehicle, metres: 2.9f * track.CentreLine.Count);
            Assert.That(race.ProgressOf(vehicle).IsLowOnFuel, Is.True);

            Time.captureDeltaTime = 0.05f;
            yield return null;
            var changes = 0;
            var last = ShownColour;
            for (var i = 0; i < 40; i++)
            {
                yield return null;
                if (ShownColour != last) changes++;
                last = ShownColour;
            }
            Assert.That(changes, Is.InRange(4, 12), "in two seconds, not faster than three times a second");
        }

        [UnityTest]
        public IEnumerator With_an_empty_tank_a_blinking_pump_symbol_takes_the_place_of_the_position()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            yield return null;
            var badge = TestScene.Screen.Q<Label>("place");
            Assert.That(badge.text, Is.EqualTo("1"));

            Carry(vehicle, metres: 3.6f * track.CentreLine.Count);
            Assert.That(race.ProgressOf(vehicle).IsLimping, Is.True);
            Time.captureDeltaTime = 0.05f;
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(badge.text, Is.Empty);
            Assert.That(badge.resolvedStyle.backgroundImage.texture.name, Is.EqualTo("Fuel Pump"));
            Assert.That(TestScene.Shown("message"), Is.Empty);

            var above = vehicle.transform.Find("Fuel Warning").gameObject;
            var changes = 0;
            var wasShown = badge.visible;
            for (var i = 0; i < 40; i++)
            {
                yield return null;
                if (badge.visible != wasShown) changes++;
                wasShown = badge.visible;
                Assert.That(above.activeSelf, Is.False, "one symbol is enough");
            }
            Assert.That(changes, Is.InRange(4, 12), "in two seconds");
        }

        [UnityTest]
        public IEnumerator Without_refuelling_only_the_position_is_shown()
        {
            race.HasRefuelling = false;
            TestScene.Join();
            yield return null;
            Assert.That(Rings, Is.Empty);
            Assert.That(TestScene.AllShown("place"), Is.EqualTo(new[] { "1" }));
        }

        [UnityTest]
        public IEnumerator Only_the_Players_on_this_PC_have_a_ring_and_a_number()
        {
            TestScene.Join();
            TestScene.Join();
            var bot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            bot.GetComponent<PlayerControls>().enabled = false;
            race.Enter(bot, usesFuel: false);
            yield return null;
            Assert.That(Rings.Length, Is.EqualTo(2));
            Assert.That(TestScene.AllShown("place"), Is.EqualTo(new[] { "1", "2" }));
        }

        [UnityTest]
        public IEnumerator The_number_is_at_the_Vehicle_and_grows_for_a_moment_when_the_position_changes()
        {
            Time.captureDeltaTime = 0.05f;
            var first = TestScene.Join();
            var second = TestScene.Join();
            TestScene.StartRace(race);
            for (var i = 0; i < 20; i++) yield return null;
            var numbers = TestScene.Screen.Query<Label>("place").ToList();
            Assert.That(numbers.Select(number => number.resolvedStyle.scale.value.x), Is.All.EqualTo(1f).Within(0.01f));
            Assert.That(numbers[0].ClassListContains("first"), Is.True);

            Carry(second, metres: 60f);
            yield return null;
            Assert.That(TestScene.AllShown("place"), Is.EqualTo(new[] { "2", "1" }));
            Assert.That(numbers[1].ClassListContains("first"), Is.True);
            Assert.That(numbers[1].resolvedStyle.scale.value.x, Is.GreaterThan(1.3f));

            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(numbers[1].resolvedStyle.scale.value.x, Is.EqualTo(1f).Within(0.01f));
            var screen = TestScene.Screen.Q("places").layout.size;
            foreach (var (vehicle, number) in new[] { (first, numbers[0]), (second, numbers[1]) })
            {
                var seen = Camera.main.WorldToViewportPoint(vehicle.transform.position);
                var offset = number.layout.center - new Vector2(seen.x * screen.x, (1f - seen.y) * screen.y);
                Assert.That(offset.x, Is.LessThan(0f), "to the left");
                Assert.That(offset.y, Is.LessThan(0f), "above");
                Assert.That(offset.magnitude, Is.LessThan(0.12f * screen.y));
            }
        }

        [UnityTest]
        public IEnumerator The_ring_lies_on_the_ground_all_around([Values(0, 78, 164, 239, 299)] int point)
        {
            var vehicle = TestScene.Join();
            TestScene.Place(vehicle, track.CentreLine[point] + Vector3.up * 0.75f, heading: 0f);
            yield return null;
            var ring = Rings.Single();
            foreach (var corner in ring.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                var place = ring.transform.TransformPoint(corner);
                Assert.That(place.y - Ground.At(place).Value.point.y, Is.InRange(0.02f, 0.25f), $"at {place}");
            }
        }

        static float ShownFuel => Shown.GetFloat("_Fuel");

        static Color ShownColour => Shown.GetColor("_BaseColor");

        static MaterialPropertyBlock Shown
        {
            get
            {
                var properties = new MaterialPropertyBlock();
                Rings.Single().GetComponent<Renderer>().GetPropertyBlock(properties);
                return properties;
            }
        }

        /// <summary>Along the middle of the road from the start line on.</summary>
        void Carry(Vehicle vehicle, float metres)
        {
            for (var i = -1; i <= metres; i++)
            {
                var point = (i + track.CentreLine.Count) % track.CentreLine.Count;
                TestScene.Place(vehicle, track.CentreLine[point] + Vector3.up * 0.75f, heading: 0f);
                race.Step(0.0001f);
            }
        }
    }
}
