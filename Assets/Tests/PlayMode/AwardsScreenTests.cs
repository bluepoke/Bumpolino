using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>When the Awards are shown and how they are skipped.</summary>
    public class AwardsScreenTests
    {
        const int Lines = 1080;

        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad gamepad;
        Keyboard keyboard;
        PanelSettings settings;
        RenderTexture screen;
        Race race;

        [SetUp]
        public void AddDevices()
        {
            devices.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void RemoveDevices()
        {
            devices.TearDown();
            TestSetup.Reset();
            TestScene.RestorePhysics();
            Object.Destroy(settings);
            Object.Destroy(screen);
        }

        [UnityTest]
        public IEnumerator They_follow_the_results_and_anyone_can_skip_them([Values("space", "enter", "buttonSouth")] string confirm)
        {
            yield return Load();
            TestScene.Join("Anna");
            TestScene.Join();
            TestScene.JoinFromElsewhere(race);
            EndRace();
            yield return Pass(4f);
            Assert.That(Shown, Is.Empty, "the results can be read");
            Assert.That(TestScene.Results().Length, Is.EqualTo(3));
            Assert.That(TestScene.Shown("again"), Is.Empty);

            yield return Pass(1f);
            Assert.That(TestScene.AllShown("award-player-name"), Is.EqualTo(new[] { "Anna", "Player 2" }), "none for the Bot");
            Assert.That(Shown, Is.EqualTo(new[] { "Clean Driver", "Clean Driver" }));
            Assert.That(TestScene.AllShown("award-reason"), Is.All.EqualTo("Bumps in all: 0"));
            Assert.That(TestScene.Shown("again"), Is.Empty);

            var button = (ButtonControl)(keyboard.TryGetChildControl(confirm) ?? gamepad.TryGetChildControl(confirm));
            yield return Tap(button);
            Assert.That(Shown, Is.Not.Empty, "not by accident");
            yield return Pass(1f);
            Assert.That(TestScene.Shown("awards-continue"), Is.EqualTo("Continue"));
            yield return Tap(keyboard.escapeKey);
            Assert.That(TestScene.AllShown("pause-option"), Is.Empty);
            Assert.That(Shown, Is.Not.Empty);

            yield return Tap(button);
            Assert.That(Shown, Is.Empty);
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Race again"), "this has not been answered yet");
            Assert.That(race, Is.SameAs(Object.FindAnyObjectByType<Race>()));
            Assert.That(TestScene.Results().Length, Is.EqualTo(3), "still there");
            Assert.That(TestScene.IsShown(TestScene.Screen.Q("race-results")), Is.True);
            yield return Pass(20f);
            Assert.That(Shown, Is.Empty, "only once");
        }

        [UnityTest]
        public IEnumerator In_a_Cup_they_wait_for_its_last_Race_and_the_ceremony([Values] bool isLastRace)
        {
            var cup = new Cup(isLastRace ? new[] { "RaceCircuit" } : new[] { "RaceCircuit", "City" }, 1);
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions(), cup);
            yield return Load();
            TestScene.Join();
            EndRace();
            yield return Pass(7f);
            Assert.That(Shown, Is.Empty);
            Assert.That(TestScene.Shown("again"), Is.EqualTo(isLastRace ? "" : "Next Race"));
            Assert.That(Object.FindAnyObjectByType<CupCeremony>().IsShowing, Is.EqualTo(isLastRace));
            yield return Pass(4f);
            Assert.That(Shown, Is.Empty, "the winner is celebrated for a while");
            yield return Pass(3f);
            Assert.That(Shown.Length, Is.EqualTo(isLastRace ? 1 : 0));
            if (!isLastRace) yield break;

            yield return Pass(1f);
            yield return Tap(gamepad.buttonSouth);
            Assert.That(TestScene.Shown("again"), Is.EqualTo("New Cup"));
            Assert.That(TestScene.Shown("winner"), Is.EqualTo("Player 1 wins the Cup!"));
        }

        [UnityTest]
        public IEnumerator A_PC_that_follows_the_Host_waits_for_what_the_Host_has_given()
        {
            yield return Load();
            race.enabled = false;
            var vehicles = Enumerable.Range(0, 3).Select(_ => Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"))).ToArray();
            for (var i = 0; i < vehicles.Length; i++) race.Follow(vehicles[i], i, i < 2 ? i + 1 : null);
            race.Accept(new RaceClock { Phase = RacePhase.Over, SecondsInPhase = 8f }, 60d, TestScene.DeltaTime);
            yield return null;
            yield return null;
            Assert.That(race.AwardOf(vehicles[0]), Is.Null, "gives none itself");
            Assert.That(Shown, Is.Empty);
            Assert.That(TestScene.Shown("again"), Is.Empty);

            race.Accept(vehicles[0], new GivenAward(Award.Bather, 12));
            yield return null;
            Assert.That(Shown, Is.Empty, "the other one has not arrived yet");
            race.Accept(vehicles[1], new GivenAward(Award.BatteringRam, 7));
            yield return null;
            yield return null;
            Assert.That(Shown, Is.EqualTo(new[] { "Bather", "Battering Ram" }));
            Assert.That(TestScene.AllShown("award-reason"), Is.EqualTo(new[] { "In the water: 12 s", "Bumps caused: 7" }));
        }

        [UnityTest]
        public IEnumerator They_are_easy_to_read_on_every_screen([Values(1, 4, 5, 8)] int players, [Values(16f / 9f, 5f / 4f, 21f / 9f)] float shape, [Values("English", "German")] string language)
        {
            Texts.Language = language;
            yield return Load();
            screen = new RenderTexture(Mathf.RoundToInt(Lines * shape), Lines, 0);
            var document = Object.FindAnyObjectByType<UIDocument>();
            settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = screen;
            document.panelSettings = settings;
            var vehicles = Enumerable.Range(0, players).Select(_ => TestScene.Join(new string('W', PlayerName.MostLetters))).ToArray();
            EndRace();
            // Those with the longest texts among them.
            for (var i = 0; i < players; i++) race.Accept(vehicles[i], new GivenAward(Award.CleanDriver - i, 1234));
            yield return Pass(6f);
            yield return Pass(1f);
            yield return null;
            Assert.That(Shown.Length, Is.EqualTo(players));

            var awards = TestScene.Screen.Q("awards");
            var plates = awards.Query("award").ToList();
            foreach (var label in awards.Query<Label>().ToList())
            {
                Assert.That(label.resolvedStyle.fontSize, Is.GreaterThanOrEqualTo(24f), label.text);
                Assert.That(label.worldBound.xMin, Is.GreaterThanOrEqualTo(0f), label.text);
                Assert.That(label.worldBound.xMax, Is.LessThanOrEqualTo(Lines * shape), label.text);
                Assert.That(label.worldBound.yMin, Is.GreaterThanOrEqualTo(0f), label.text);
                Assert.That(label.worldBound.yMax, Is.LessThanOrEqualTo(Lines), label.text);
                var needed = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                Assert.That(label.contentRect.width, Is.GreaterThanOrEqualTo(needed.x - 1f), $"{label.text} fits");
            }
            foreach (var plate in plates)
            {
                foreach (var part in plate.Query<Label>().ToList()) Assert.That(part.worldBound.xMax, Is.LessThanOrEqualTo(plate.worldBound.xMax));
                Assert.That(plate.worldBound.yMax, Is.LessThan(awards.Q("awards-continue").worldBound.yMin));
                Assert.That(plate.Q("award-picture").resolvedStyle.backgroundImage.texture, Is.Not.Null);
                Assert.That(plates.Any(other => other != plate && other.worldBound.Overlaps(plate.worldBound)), Is.False);
            }
        }

        IEnumerator Load()
        {
            yield return TestScene.Load("RaceCircuit");
            race = Object.FindAnyObjectByType<Race>();
            race.Laps = 1;
        }

        /// <summary>Carries the first one over the line. The others don't get there in time.</summary>
        void EndRace()
        {
            var track = race.Track;
            var winner = race.Standings[0];
            TestScene.StartRace(race);
            for (var i = -1; i <= track.CentreLine.Count + 1; i++)
            {
                TestScene.PlaceOnRoad(track, winner, (i + track.CentreLine.Count) % track.CentreLine.Count);
                race.Step(0.0001f);
            }
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            // So that only the test says how much time passes.
            race.enabled = false;
        }

        IEnumerator Pass(float seconds)
        {
            race.Step(seconds);
            yield return null;
            yield return null;
        }

        IEnumerator Tap(ButtonControl button)
        {
            devices.Press(button, queueEventOnly: true);
            yield return null;
            devices.Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        static string[] Shown => TestScene.AllShown("award-name");
    }
}
