using System.Collections;
using System.Collections.Generic;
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
            Assert.That(TestScene.AreHighlightsRecorded, Is.EqualTo(isWanted));
            yield return EndRace();
            Assert.That(AreShown, Is.False);
            Assert.That(TestScene.AreHighlightsRecorded, Is.False, "nobody needs that any more");
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator They_show_at_half_speed_and_from_close_by_where_everything_was_and_then_all_is_as_before()
        {
            yield return Load();
            var way = new List<Vector3>();
            var camera = Camera.main;
            var before = (camera.transform.rotation, camera.fieldOfView, camera.nearClipPlane);
            Assert.That(vehicle.GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * 12f;
            yield return Drive(2f, () => way.Add(vehicle.transform.position));
            vehicle.GetComponent<Ejection>().CutShort();
            yield return EndRace();
            var body = vehicle.GetComponentsInChildren<MeshRenderer>().First(part => part.enabled);
            var loudspeaker = Object.FindAnyObjectByType<Loudspeaker>();

            var shown = new List<Vector3>();
            var last = new GameObject("After everything").AddComponent<AfterEverything>();
            var seen = Vector3.zero;
            last.Happens += () => seen = camera.WorldToViewportPoint(Highlights.PlaceOf(vehicle).Place);
            while (AreShown)
            {
                yield return Drive(TestScene.DeltaTime);
                if (!AreShown) break;
                // At the end the contest itself is faded in again.
                if (shown.Count * TestScene.DeltaTime > 4.2f) continue;
                shown.Add(Highlights.PlaceOf(vehicle).Place);
                if (shown.Count * TestScene.DeltaTime < 0.4f) continue;
                Assert.That(body.forceRenderingOff, Is.True, "it is somewhere else by now");
                Assert.That(loudspeaker.GetComponents<AudioSource>(), Has.All.Matches<AudioSource>(source => source.mute));
                Assert.That(seen.z is > 0f and < 25f && seen.x is > 0f and < 1f && seen.y is > 0f and < 1f, $"loses sight of it at {seen} after {shown.Count * TestScene.DeltaTime:F2} s");
            }
            Assert.That(Vector3.Distance(shown[^1], vehicle.transform.position), Is.GreaterThan(1f));
            // Half a second of the contest takes a whole one.
            var (from, to) = (way.FindIndex(place => Vector3.Distance(place, way[0]) > 2f), way.FindIndex(place => Vector3.Distance(place, way[0]) > 7f));
            var (shownFrom, shownTo) = (shown.FindIndex(place => Passed(place) > 2f), shown.FindIndex(place => Passed(place) > 7f));
            Assert.That(shownTo - shownFrom, Is.EqualTo(2 * (to - from)).Within(3));
            float Passed(Vector3 place) => Vector3.Dot(place - way[0], (way[to] - way[0]).normalized);

            yield return Drive(TestScene.DeltaTime);
            Assert.That(body.forceRenderingOff, Is.False);
            Assert.That(loudspeaker.GetComponents<AudioSource>(), Has.None.Matches<AudioSource>(source => source.mute));
            Assert.That((camera.fieldOfView, camera.nearClipPlane), Is.EqualTo((before.fieldOfView, before.nearClipPlane)));
            Assert.That(camera.transform.position.y, Is.GreaterThan(20f));
            Assert.That(Quaternion.Angle(camera.transform.rotation, before.rotation), Is.LessThan(10f));
        }

        [UnityTest]
        public IEnumerator Whoever_has_seen_the_Race_through_the_Chase_View_hears_what_is_shown_and_not_what_is_around_them()
        {
            new GameOptions { HasChaseView = true }.Save();
            yield return Load();
            Assert.That(ChaseView.Followed, Is.SameAs(vehicle));
            yield return Crash(vehicle);
            yield return EndRace();
            TestScene.PlaceOnRoad(race.Track, vehicle, 300f);
            var other = race.Standings.First(one => one != vehicle);
            var heard = 0f;
            new GameObject("After everything").AddComponent<AfterEverything>().Happens += () =>
            {
                other.transform.position = Highlights.PlaceOf(vehicle).Place;
                heard = Object.FindAnyObjectByType<Loudspeaker>().Hear(other, out _);
            };
            yield return Drive(1f);
            Assert.That(AreShown, Is.True);
            Assert.That(ChaseView.IsShown, Is.False);
            Assert.That(heard, Is.GreaterThan(0.3f));

            while (AreShown) yield return Drive(TestScene.DeltaTime);
            yield return Drive(TestScene.DeltaTime);
            Assert.That(ChaseView.Followed, Is.SameAs(vehicle));
            Assert.That(Camera.main.clearFlags, Is.EqualTo(CameraClearFlags.Skybox));
        }

        [UnityTest]
        public IEnumerator Whatever_has_jumped_does_not_glide_across_the_picture()
        {
            yield return Load();
            Assert.That(vehicle.GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);
            yield return Drive(0.7f);
            var before = vehicle.transform.position;
            TestScene.PlaceOnRoad(race.Track, vehicle, 200f);
            var after = vehicle.transform.position;
            yield return Drive(1.3f);
            vehicle.GetComponent<Ejection>().CutShort();
            yield return EndRace();
            yield return Drive(0.3f);
            var isThere = false;
            for (var seconds = 0.4f; seconds < 4.2f; seconds += TestScene.DeltaTime)
            {
                var place = Highlights.PlaceOf(vehicle).Place;
                Assert.That(Mathf.Min(Vector3.Distance(place, before), Vector3.Distance(place, after)), Is.LessThan(5f));
                isThere |= Vector3.Distance(place, before) < 5f;
                yield return Drive(TestScene.DeltaTime);
            }
            Assert.That(isThere, Is.True);
        }

        [UnityTest]
        public IEnumerator Both_Halves_make_room_for_them_and_come_back()
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return Load(players: 2);
            yield return Crash(vehicle);
            Assert.That(SplitScreen.Views.Count, Is.EqualTo(2));
            yield return EndRace();
            yield return Drive(0.5f);
            Assert.That(AreShown, Is.True);
            Assert.That(SplitScreen.Views.Count, Is.EqualTo(1));
            Assert.That(Camera.main.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
            while (AreShown) yield return Drive(TestScene.DeltaTime);
            yield return Drive(0.1f);
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator The_next_contest_can_begin_in_the_middle_of_them()
        {
            yield return Load();
            yield return Crash(vehicle);
            yield return EndRace();
            yield return Drive(1f);
            Assert.That(AreShown, Is.True);
            yield return Load();
            Assert.That(AreShown, Is.False);
            Assert.That(Object.FindAnyObjectByType<Loudspeaker>().GetComponents<AudioSource>(), Has.None.Matches<AudioSource>(source => source.mute));
            Assert.That(UnityEngine.SceneManagement.SceneManager.sceneCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator They_come_after_every_Race_of_a_Cup()
        {
            var options = new GameOptions { IsCup = true };
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], options, RaceSetup.NewCup(options, new[] { "RaceCircuit", "City" }, new string[0]));
            yield return Load();
            yield return Crash(vehicle);
            yield return EndRace();
            Assert.That(AreShown, Is.True);
            Assert.That(TestScene.AllShown("points"), Is.Empty);
            while (AreShown) yield return Drive(TestScene.DeltaTime);
            yield return Drive(0.1f);
            Assert.That(TestScene.AllShown("points"), Is.EqualTo(new[] { "10", "8" }));
        }

        [UnityTest]
        public IEnumerator A_Knockout_shows_the_ejector_seat_that_has_decided_it_flying_away()
        {
            yield return Load(isKnockout: true);
            var loser = race.Standings.First(other => other != vehicle);
            TestScene.DriveLap(race, vehicle);
            for (var seconds = 0f; !AreShown && seconds < 5f; seconds += TestScene.DeltaTime) yield return Drive(TestScene.DeltaTime);
            Assert.That(loser.IsOut, Is.True);
            Assert.That(AreShown, Is.True);
            var highest = 0f;
            var seen = 0;
            var pictures = 0;
            var camera = Camera.main;
            new GameObject("After everything").AddComponent<AfterEverything>().Happens += () =>
            {
                if (!AreShown) return;
                var place = Highlights.PlaceOf(loser);
                highest = Mathf.Max(highest, place.Driver.y - place.Place.y);
                pictures++;
                var inPicture = camera.WorldToViewportPoint(place.Driver);
                if (inPicture.z > 0f && inPicture.x is > 0f and < 1f && inPicture.y is > 0f and < 1f) seen++;
            };
            yield return Drive(3.8f);
            Assert.That(highest, Is.GreaterThan(4f));
            Assert.That(seen, Is.GreaterThan(0.85f * pictures), $"of {pictures}");
        }

        [UnityTest]
        public IEnumerator Autoball_shows_a_Goal_from_where_one_can_see_it()
        {
            yield return TestScene.Load("Stadium");
            TestScene.LeaveOutPowerUpCrates();
            var autoball = Object.FindAnyObjectByType<Autoball>();
            var vehicles = Enumerable.Range(0, 2).Select(_ => TestScene.Join()).ToArray();
            TestScene.StartRace(autoball);
            autoball.enabled = false;
            Time.captureDeltaTime = TestScene.DeltaTime;
            var scorer = vehicles.First(one => autoball.TeamOf(one) == Team.Dots);
            for (var seconds = 0f; seconds < 0.5f; seconds += TestScene.DeltaTime) yield return Play();
            // Whoever scores now has won.
            autoball.Accept(new AutoballGame { SecondsPlayed = AutoballRules.SecondsOfGame + 5f, GoalsOfStripes = 1, GoalsOfDots = 1 });
            var goal = autoball.Arena.MiddleOfGoal(-1);
            autoball.Ball.PlaceAt(goal, 0f);
            TestScene.Place(scorer, goal + new Vector3(4.6f, TestScene.RideHeight, 0f), -90f);
            for (var seconds = 0f; !AreShown && seconds < 8f; seconds += TestScene.DeltaTime) yield return Play();
            Assert.That(autoball.Game.GoalsOfDots, Is.EqualTo(2));
            Assert.That(AreShown, Is.True);
            var camera = Camera.main;
            var inPicture = Vector3.zero;
            new GameObject("After everything").AddComponent<AfterEverything>().Happens += () => inPicture = camera.WorldToViewportPoint(goal);
            // The Ball goes in a little later than in the middle.
            for (var seconds = 0f; seconds < 2.6f; seconds += TestScene.DeltaTime) yield return Play();
            Assert.That(inPicture.z is > 0f and < 30f && inPicture.x is > 0f and < 1f && inPicture.y is > 0f and < 1f, $"at {inPicture}");

            IEnumerator Play()
            {
                autoball.Step(TestScene.DeltaTime);
                foreach (var one in vehicles) one.Step(one == scorer && autoball.Clock.IsRunning ? new VehicleInput { Throttle = 1f } : default, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                yield return null;
            }
        }

        static bool AreShown => TestScene.IsShown(TestScene.Screen.Q("highlights"));

        /// <summary>By then the camera is where it takes the picture from.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class AfterEverything : MonoBehaviour
        {
            public event System.Action Happens;

            void LateUpdate() => Happens?.Invoke();
        }

        IEnumerator Load(int players = 1, bool isKnockout = false)
        {
            yield return TestScene.Load("RaceCircuit");
            TestScene.LeaveOutPowerUpCrates();
            race = Object.FindAnyObjectByType<Race>();
            race.Laps = 1;
            race.IsKnockout = isKnockout;
            vehicle = TestScene.Join();
            var other = players == 2 ? TestScene.Join() : TestScene.JoinFromElsewhere(race);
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
            TestScene.DriveLap(race, race.Standings[0]);
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return Drive(0.1f);
        }

        IEnumerator Drive(float seconds, System.Action afterStep = null)
        {
            for (var time = 0f; time < seconds - 0.001f; time += TestScene.DeltaTime)
            {
                race.Step(TestScene.DeltaTime);
                foreach (var one in race.Standings) one.Step(default, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                afterStep?.Invoke();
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
