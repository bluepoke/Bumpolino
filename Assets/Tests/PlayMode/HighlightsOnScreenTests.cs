using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>When the Highlights are shown, and that everything is as it was afterwards.</summary>
    public class HighlightsOnScreenTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad gamepad;
        Keyboard keyboard;
        Race race;
        Vehicle vehicle;

        [SetUp]
        public void AddDevices()
        {
            devices.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            devices.TearDown();
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator They_come_before_the_results_which_can_be_read_as_long_as_usual_afterwards()
        {
            yield return Load();
            yield return Crash(vehicle);
            yield return EndRace();
            Assert.That(AreShown, Is.True);
            Assert.That(TestScene.Shown("highlights-heading"), Is.EqualTo("Highlights"));
            var seconds = 0f;
            for (; AreShown && seconds < 20f; seconds += TestScene.DeltaTime)
            {
                Assert.That(TestScene.Results(), Is.Empty);
                Assert.That(TestScene.Shown("again"), Is.Empty);
                Assert.That(TestScene.Screen.Q("player-displays").resolvedStyle.opacity, Is.Zero, "nothing covers the picture");
                yield return Drive(TestScene.DeltaTime);
            }
            Assert.That(seconds, Is.InRange(4f, 5.5f), "a single one");

            yield return Drive(0.1f);
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
            yield return Drive(4f);
            Assert.That(TestScene.AllShown("award-name"), Is.Empty, "there is time to read the results");
            yield return Drive(1.5f);
            Assert.That(TestScene.AllShown("award-name"), Is.Not.Empty);
        }

        [UnityTest]
        public IEnumerator Anyone_on_this_PC_can_skip_all_of_them([Values("space", "enter", "buttonSouth")] string confirm)
        {
            yield return Load();
            for (var i = 0; i < 3; i++) yield return Crash(vehicle);
            yield return EndRace();
            var button = (ButtonControl)(keyboard.TryGetChildControl(confirm) ?? gamepad.TryGetChildControl(confirm));
            yield return Tap(button);
            Assert.That(AreShown, Is.True, "not by accident");
            yield return Drive(1f);
            Assert.That(TestScene.Shown("highlights-skip"), Is.EqualTo("Skip"));
            yield return Tap(keyboard.escapeKey);
            Assert.That(TestScene.AllShown("pause-option"), Is.Empty);
            Assert.That(AreShown, Is.True);

            yield return Tap(button);
            Assert.That(AreShown, Is.False);
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
            Assert.That(TestScene.Shown("again"), Is.Empty, "this has not been answered yet");
            yield return Drive(4f);
            Assert.That(AreShown, Is.False);
        }

        [UnityTest]
        public IEnumerator The_results_appear_at_once_if_nothing_has_happened_or_nobody_wants_to_see_it([Values] bool isWanted)
        {
            new GameOptions { HasHighlights = isWanted }.Save();
            yield return Load();
            if (!isWanted) yield return Crash(vehicle);
            yield return EndRace();
            Assert.That(AreShown, Is.False);
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
        }

        static bool AreShown => TestScene.IsShown(TestScene.Screen.Q("highlights"));

        IEnumerator Load()
        {
            yield return TestScene.Load("RaceCircuit");
            TestScene.LeaveOutPowerUpCrates();
            race = Object.FindAnyObjectByType<Race>();
            race.Laps = 1;
            vehicle = TestScene.Join();
            var other = TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            TestScene.PlaceOnRoad(race.Track, vehicle, 60f);
            TestScene.PlaceOnRoad(race.Track, other, 100f);
            race.enabled = false;
            Time.captureDeltaTime = TestScene.DeltaTime;
            yield return Drive(0.5f);
        }

        IEnumerator Crash(Vehicle who)
        {
            Assert.That(who.GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);
            yield return Drive(2f);
            who.GetComponent<Ejection>().CutShort();
            who.GetComponent<Ejection>().Step(EjectionRules.SecondsOfProtection);
            yield return Drive(0.5f);
        }

        /// <summary>Carries the first one over the line. The other one doesn't get there in time.</summary>
        IEnumerator EndRace()
        {
            var (track, winner) = (race.Track, race.Standings[0]);
            for (var i = -1; i <= track.CentreLine.Count + 1; i++)
            {
                TestScene.PlaceOnRoad(track, winner, (i + track.CentreLine.Count) % track.CentreLine.Count);
                race.Step(0.0001f);
            }
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return Drive(0.1f);
        }

        IEnumerator Drive(float seconds)
        {
            for (var time = 0f; time < seconds - 0.001f; time += TestScene.DeltaTime)
            {
                race.Step(TestScene.DeltaTime);
                foreach (var one in race.Standings) one.Step(default, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                yield return null;
            }
        }

        IEnumerator Tap(ButtonControl button)
        {
            devices.Press(button, queueEventOnly: true);
            yield return Drive(TestScene.DeltaTime);
            devices.Release(button, queueEventOnly: true);
            yield return Drive(2f * TestScene.DeltaTime);
        }
    }
}
