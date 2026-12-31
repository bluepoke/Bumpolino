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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>From the start of the game to the menu.</summary>
    public class TitleTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad gamepad;
        Keyboard keyboard;

        [SetUp]
        public void AddDevices()
        {
            devices.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            RaceSetup.Current = null;
            GameOptions.Forget();
        }

        [TearDown]
        public void LeaveTitle()
        {
            if (Title) Object.DestroyImmediate(Title.gameObject);
            devices.TearDown();
            TestSetup.Reset();
        }

        [Test]
        public void The_game_starts_with_it() => Assert.That(EditorBuildSettings.scenes.First(scene => scene.enabled).path, Does.EndWith("/Title.unity"));

        [UnityTest]
        public IEnumerator Four_Bots_race_behind_it_and_the_whole_Track_is_in_view()
        {
            yield return StartGame();
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(race.Clock.IsRunning, "nobody has to wait for the light");
            Assert.That(race.Standings.Count, Is.EqualTo(4));
            Assert.That(race.Standings.Select(race.PlayerNumberOf), Is.All.Null);
            Assert.That(race.HasRefuelling, Is.True);
            for (var i = 0; i < race.Track.CentreLine.Count; i++)
                foreach (var side in new[] { -1f, 1f })
                {
                    var place = Camera.main.WorldToViewportPoint(race.Track.PointBeside(i, side * race.Track.RoadWidth / 2f));
                    Assert.That(place.x, Is.InRange(0f, 1f));
                    Assert.That(place.y, Is.InRange(0f, 1f));
                }
        }

        [UnityTest]
        public IEnumerator There_are_no_Highlights_of_it_and_nothing_is_recorded_for_them()
        {
            yield return StartGame();
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(race.Standings[0].GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);
            for (var end = Time.time + 2f; Time.time < end;)
            {
                yield return null;
                Assert.That(Highlights.AreAwaited, Is.False);
            }
            Assert.That(TestScene.AreHighlightsRecorded, Is.False);

            // Even if it had an end.
            race.enabled = false;
            race.Laps = 1;
            TestScene.DriveLap(race, race.Standings[0]);
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            for (var i = 0; i < 10; i++)
            {
                yield return null;
                Assert.That(Highlights.AreShown, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator Only_the_title_what_to_do_and_the_version_can_be_read([Values("English", "German")] string language)
        {
            Texts.Language = language;
            yield return StartGame();
            var screens = Object.FindObjectsByType<UIDocument>().Select(document => document.rootVisualElement).Where(TestScene.IsShown).ToArray();
            Assert.That(screens.Length, Is.EqualTo(1));
            Assert.That(screens[0].Q("lettering").resolvedStyle.backgroundImage.texture, Is.Not.Null);
            Assert.That(screens[0].Query<Label>().ToList().Select(label => label.text), Is.EqualTo(new[] { language == "English" ? "Press button" : "Taste drücken", $"Version {Application.version}" }));
        }

        [UnityTest]
        public IEnumerator Every_button_and_every_key_only_leads_to_the_menu([Values("space", "enter", "escape", "f5", "buttonSouth", "start", "rightTrigger", "dpad/up")] string button)
        {
            yield return StartGame();
            var before = JsonUtility.ToJson(GameOptions.Load());
            var control = (ButtonControl)(keyboard.TryGetChildControl(button) ?? gamepad.TryGetChildControl(button));
            devices.Press(control, queueEventOnly: true);
            yield return ArriveInMenu();
            for (var i = 0; i < 5; i++) yield return null;
            devices.Release(control, queueEventOnly: true);
            for (var i = 0; i < 5; i++) yield return null;

            Assert.That(Title, Is.False.Or.Null);
            Assert.That(Object.FindObjectsByType<Race>(), Is.Empty);
            Assert.That(RaceSetup.Current, Is.Null);
            Assert.That(Object.FindObjectsByType<Vehicle>(), Is.Empty, "nobody has joined");
            Assert.That(TestScene.AllShown("caption"), Has.Member("Race").And.Member("Quit"), "still on the first page");
            Assert.That(JsonUtility.ToJson(GameOptions.Load()), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator Whoever_is_in_a_hurry_does_not_have_to_wait_for_the_Track()
        {
            yield return SceneManager.LoadSceneAsync("Title");
            devices.Press(keyboard.spaceKey, queueEventOnly: true);
            yield return null;
            devices.Release(keyboard.spaceKey, queueEventOnly: true);
            yield return ArriveInMenu();
        }

        [UnityTest]
        public IEnumerator A_stick_that_is_not_at_rest_does_nothing()
        {
            yield return StartGame();
            devices.Set(gamepad.leftStick, Vector2.up, queueEventOnly: true);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Title.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator Every_Track_of_the_menu_can_be_behind_it()
        {
            yield return SceneManager.LoadSceneAsync("Menu");
            var offered = TracksOf(Object.FindAnyObjectByType<MainMenu>());
            yield return SceneManager.LoadSceneAsync("Title");
            Assert.That(TracksOf(Title), Is.EqualTo(offered));
            yield return WaitForTrack();
        }

        static TitleScreen Title => Object.FindAnyObjectByType<TitleScreen>();

        static string[] TracksOf(Object screen)
        {
            var tracks = new SerializedObject(screen).FindProperty("tracks");
            return Enumerable.Range(0, tracks.arraySize).Select(i => tracks.GetArrayElementAtIndex(i).stringValue).ToArray();
        }

        static IEnumerator StartGame()
        {
            yield return SceneManager.LoadSceneAsync("Title");
            yield return WaitForTrack();
        }

        static IEnumerator WaitForTrack()
        {
            yield return WaitFor<Race>();
            for (var i = 0; i < 3; i++) yield return null;
        }

        static IEnumerator ArriveInMenu() => WaitFor<MainMenu>();

        static IEnumerator WaitFor<T>() where T : Object
        {
            for (var giveUp = Time.realtimeSinceStartup + 20f; !Object.FindAnyObjectByType<T>();)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(giveUp));
                yield return null;
            }
        }
    }
}
