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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>Interrupts a Race with virtual devices, in real time.</summary>
    public class PauseTests
    {
        const int Lines = 1080;

        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad gamepad;
        Keyboard keyboard;
        PanelSettings settings;
        RenderTexture screen;

        [SetUp]
        public void AddDevices()
        {
            devices.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [UnityTearDown]
        public IEnumerator RemoveDevices()
        {
            if (NetworkPlay.Current) Object.DestroyImmediate(NetworkPlay.Current.gameObject);
            yield return SceneManager.LoadSceneAsync("TestArea");
            devices.TearDown();
            TestSetup.Reset();
            TestScene.RestorePhysics();
            Object.Destroy(settings);
            Object.Destroy(screen);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(AudioListener.pause, Is.False);
        }

        [UnityTest]
        public IEnumerator Everything_stands_still_until_the_Race_goes_on([Values("escape", "start")] string button)
        {
            yield return StartRace(bots: BotChoice.Medium);
            yield return LetBotsIn();
            TestScene.StartRace(Race);
            yield return new WaitForSeconds(2f);
            Assert.That(Race.Standings.Any(vehicle => vehicle.ForwardSpeed > 3f), Is.True);

            yield return Tap(ButtonOf(button));
            Assert.That(Options, Is.EqualTo(new[] { "Continue", "Restart the Race", "Back to the menu" }));
            Assert.That(AudioListener.pause, Is.True);
            var before = Everything();
            var speed = Race.Standings.Sum(vehicle => vehicle.ForwardSpeed);
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.That(Everything(), Is.EqualTo(before));

            var clock = Race.Clock.SecondsInPhase;
            yield return Tap(ButtonOf(button));
            Assert.That(Options, Is.Empty);
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(Race.Clock.SecondsInPhase - clock, Is.LessThan(0.5f));
            Assert.That(Race.Standings.Sum(vehicle => vehicle.ForwardSpeed), Is.EqualTo(speed).Within(0.3f * speed), "nobody has to start again");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Everything(), Is.Not.EqualTo(before));
            var camera = Camera.main.transform.position;
            Assert.That(float.IsNaN(camera.x + camera.y + camera.z), Is.False);
        }

        [UnityTest]
        public IEnumerator It_can_be_opened_from_the_start_until_the_results_appear()
        {
            yield return StartRace(laps: 1);
            Assert.That(Race.Clock.Phase, Is.EqualTo(RacePhase.Gathering));
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options, Is.Not.Empty);
            yield return Tap(keyboard.escapeKey);
            while (Race.Clock.Phase != RacePhase.Lights) Race.Step(0.1f);
            yield return Tap(gamepad.startButton);
            Assert.That(Options, Is.Not.Empty);
            yield return Tap(gamepad.startButton);
            Assert.That(Options, Is.Empty);

            yield return FinishRace();
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options, Is.Empty);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator It_can_not_be_opened_behind_the_title()
        {
            RaceSetup.ForShow("Desert").StartRace();
            yield return null;
            yield return null;
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options, Is.Empty);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator Whoever_continues_neither_brakes_nor_uses_their_Power_Up_by_that([Values("space", "enter", "buttonSouth")] string confirm)
        {
            var share = confirm == "buttonSouth" ? new DeviceShare(gamepad) : DeviceShare.HalvesOf(keyboard)[confirm == "space" ? 0 : 1];
            yield return StartRace(share: share);
            TestScene.StartRace(Race);
            var vehicle = Player;
            Assert.That(vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Shield), Is.True);

            // Whatever was selected the last time.
            yield return Tap(keyboard.escapeKey, keyboard.downArrowKey);
            Assert.That(Selected, Is.EqualTo("Restart the Race"));
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            Assert.That(Selected, Is.EqualTo("Continue"));

            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * 10f;
            devices.Press(ButtonOf(confirm), queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(Options, Is.Empty);
            yield return new WaitForSeconds(0.4f);
            Assert.That(vehicle.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.Shield));
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(7f), "the handbrake is off");

            devices.Release(ButtonOf(confirm), queueEventOnly: true);
            yield return new WaitForSeconds(0.1f);
            if (confirm == "space") yield break;
            devices.Press(ButtonOf(confirm), queueEventOnly: true);
            yield return new WaitForSeconds(0.1f);
            Assert.That(vehicle.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.None), "but it works again");
        }

        [UnityTest]
        public IEnumerator Whoever_holds_the_handbrake_all_along_still_does_afterwards()
        {
            yield return StartRace(share: new DeviceShare(gamepad));
            TestScene.StartRace(Race);
            Player.GetComponent<Rigidbody>().linearVelocity = Player.transform.forward * 15f;
            devices.Press(gamepad.buttonWest, queueEventOnly: true);
            yield return null;
            yield return Tap(keyboard.escapeKey, keyboard.spaceKey);
            Assert.That(Options, Is.Empty);
            var speed = Player.ForwardSpeed;
            yield return new WaitForSeconds(0.4f);
            Assert.That(Player.ForwardSpeed, Is.LessThan(speed - 3f));
        }

        [UnityTest]
        public IEnumerator Restarting_a_Race_of_a_Cup_counts_nothing_and_keeps_the_grid()
        {
            yield return StartRace(laps: 1, bots: BotChoice.Mixed, cup: new Cup(new[] { "City", "RaceCircuit" }, 7));
            yield return LetBotsIn();
            var levels = Object.FindAnyObjectByType<Bots>().Levels.ToArray();
            yield return FinishRace();
            RaceSetup.RaceOn(Race);
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("RaceCircuit"));
            yield return LetBotsIn();
            var before = Grid();
            Assert.That(before.Sum(entry => entry.points), Is.EqualTo(39), "all of them have points from the first Race");

            var interrupted = Race;
            yield return Choose("Restart the Race");
            Assert.That(Race, Is.Not.SameAs(interrupted));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("RaceCircuit"));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(Race.Clock.Phase, Is.EqualTo(RacePhase.Gathering));
            Assert.That(Race.Configuration.Laps, Is.EqualTo(1));
            Assert.That(RaceSetup.Current.Stage?.Race, Is.EqualTo(2));
            yield return LetBotsIn();
            Assert.That(Grid(), Is.EqualTo(before));
            Assert.That(Object.FindAnyObjectByType<Bots>().Levels, Is.EqualTo(levels));
        }

        [UnityTest]
        public IEnumerator Whoever_is_out_of_a_Knockout_can_still_pause_and_restart_it()
        {
            yield return StartRace(bots: BotChoice.Easy, contest: ContestKind.Knockout);
            yield return LetBotsIn();
            TestScene.StartRace(Race);
            var progress = Race.ProgressOf(Player);
            (progress.OutAtPosition, progress.WentOutAt) = (8, 0f);
            Race.Accept(Player, progress, 8);
            Assert.That(Player.IsOut, Is.True);
            yield return null;

            var interrupted = Race;
            yield return Choose("Restart the Knockout");
            Assert.That(Race, Is.Not.SameAs(interrupted));
            Assert.That((Race.Kind, Race.Clock.Phase, Player.IsOut), Is.EqualTo((ContestKind.Knockout, RacePhase.Gathering, false)));
        }

        [UnityTest]
        public IEnumerator Autoball_stands_still_too_and_begins_afresh_with_the_same_Teams()
        {
            var player = new PlayerChoice(new DeviceShare(gamepad));
            player.ChangeTeam();
            new RaceSetup(new[] { player }, new GameOptions { Contest = ContestKind.Autoball, Bots = BotChoice.Easy }).StartRace();
            yield return null;
            yield return null;
            var interrupted = Object.FindAnyObjectByType<Autoball>();
            var team = interrupted.TeamOf(Player);
            TestScene.StartRace(interrupted);
            interrupted.Ball.Body.linearVelocity = Vector3.right * 10f;
            yield return Tap(keyboard.escapeKey);
            var place = interrupted.Ball.transform.position;
            var played = interrupted.Game.SecondsPlayed;
            for (var i = 0; i < 10; i++) yield return null;
            Assert.That((interrupted.Ball.transform.position, interrupted.Game.SecondsPlayed), Is.EqualTo((place, played)));

            yield return Tap(keyboard.escapeKey);
            yield return Choose("Restart Autoball");
            var autoball = Object.FindAnyObjectByType<Autoball>();
            Assert.That(autoball, Is.Not.SameAs(interrupted));
            Assert.That((autoball.Clock.Phase, autoball.TeamOf(Player)), Is.EqualTo((RacePhase.Gathering, team)));
        }

        [UnityTest]
        public IEnumerator A_network_game_goes_on_and_everybody_can_choose_what_is_up_to_them()
        {
            yield return StartRace();
            var game = PretendedGame.Begin();
            game.IsIn = true;
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options, Is.EqualTo(new[] { "Continue", "Leave the game" }));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(AudioListener.pause, Is.False);

            game.IsHere = true;
            yield return null;
            Assert.That(Options, Is.EqualTo(new[] { "Continue", "Back to the lobby", "Close the LAN game" }));
            game.IsServed = true;
            yield return Tap(gamepad.dpad.down);
            Assert.That(Options, Is.EqualTo(new[] { "Continue", "Back to the lobby", "Leave the game" }));
            Assert.That(Selected, Is.EqualTo("Back to the lobby"));
            game.IsHere = false;
            yield return null;
            Assert.That(Selected, Is.EqualTo("Continue"), "somebody else has the lead now");

            game.IsHere = true;
            yield return Tap(gamepad.dpad.down, gamepad.buttonSouth);
            Assert.That(game.EndedRaces, Is.EqualTo(1));
            Assert.That(Options, Is.Empty);
            yield return Tap(gamepad.startButton, gamepad.dpad.up, gamepad.buttonSouth);
            Assert.That(game.IsIn, Is.False);
        }

        [UnityTest]
        public IEnumerator In_a_network_game_it_makes_way_for_the_results()
        {
            yield return StartRace(laps: 1);
            PretendedGame.Begin().IsIn = true;
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options, Is.Not.Empty);
            yield return FinishRace();
            Assert.That(Options, Is.Empty);
            Assert.That(TestScene.Results().Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator It_is_easy_to_read_on_every_screen([Values(16f / 9f, 5f / 4f, 21f / 9f)] float shape, [Values("English", "German")] string language)
        {
            Texts.Language = language;
            yield return StartRace();
            var game = PretendedGame.Begin();
            game.IsIn = game.IsHere = true;
            screen = new RenderTexture(Mathf.RoundToInt(Lines * shape), Lines, 0);
            var document = Object.FindAnyObjectByType<UIDocument>();
            settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = screen;
            document.panelSettings = settings;
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options.Length, Is.EqualTo(3));
            foreach (var label in Menu.Query<Label>().ToList())
            {
                Assert.That(label.resolvedStyle.fontSize, Is.GreaterThanOrEqualTo(28f));
                Assert.That(label.worldBound.xMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(label.worldBound.xMax, Is.LessThanOrEqualTo(Lines * shape));
                Assert.That(label.worldBound.yMax, Is.LessThanOrEqualTo(Lines));
            }
            Assert.That(Menu.worldBound.width, Is.EqualTo(Lines * shape).Within(1f), "covers everything");
            Assert.That(Menu.worldBound.height, Is.EqualTo(Lines).Within(1f));
        }

        IEnumerator StartRace(int laps = 5, BotChoice? bots = null, Cup cup = null, DeviceShare? share = null, ContestKind contest = ContestKind.Race)
        {
            var player = new PlayerChoice(share ?? new DeviceShare(gamepad));
            new RaceSetup(new[] { player }, new GameOptions { Contest = contest, Track = "RaceCircuit", Laps = laps, Bots = bots }, cup).StartRace();
            yield return null;
            yield return null;
            Assert.That(Object.FindAnyObjectByType<LocalPlayers>().Vehicles.Count, Is.EqualTo(1));
        }

        static IEnumerator LetBotsIn()
        {
            while (Race.Clock.Phase == RacePhase.Gathering) Race.Step(0.5f);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(Race.Standings.Count, Is.EqualTo(8));
        }

        /// <summary>Carries the Player over the line. The others don't get there in time.</summary>
        static IEnumerator FinishRace()
        {
            Physics.simulationMode = SimulationMode.Script;
            var race = Race;
            var line = race.Track.CentreLine;
            TestScene.WaitForGreen(race);
            for (var i = -1; i <= line.Count + 1; i++)
            {
                Player.GetComponent<Rigidbody>().position = line[(i + line.Count) % line.Count] + Vector3.up * 0.75f;
                race.Step(0.0001f);
            }
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            TestScene.RestorePhysics();
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return null;
            yield return null;
        }

        IEnumerator Choose(string option)
        {
            yield return Tap(keyboard.escapeKey);
            Assert.That(Options, Does.Contain(option));
            for (var i = 0; i < 5 && Selected != option; i++) yield return Tap(keyboard.sKey);
            Assert.That(Selected, Is.EqualTo(option));
            yield return Tap(keyboard.spaceKey);
            yield return null;
        }

        IEnumerator Tap(params ButtonControl[] buttons)
        {
            foreach (var button in buttons)
            {
                devices.Press(button, queueEventOnly: true);
                yield return null;
                devices.Release(button, queueEventOnly: true);
                yield return null;
                yield return null;
            }
        }

        ButtonControl ButtonOf(string name) => (ButtonControl)(keyboard.TryGetChildControl(name) ?? gamepad.TryGetChildControl(name));

        static Race Race => Object.FindAnyObjectByType<Race>();

        static Vehicle Player => Object.FindAnyObjectByType<LocalPlayers>().Vehicles[0];

        static (Vector3Int place, int points)[] Grid() =>
            Race.Standings.OrderBy(Race.MarkerOf).Select(vehicle => (Vector3Int.RoundToInt(vehicle.transform.position), Race.CupPointsOf(vehicle))).ToArray();

        /// <summary>Where all things that can move are, and what the clocks say.</summary>
        static string[] Everything() => Object.FindObjectsByType<Rigidbody>()
            .Select(body => $"{body.name} {body.transform.position:F4} {body.transform.rotation.eulerAngles:F3}").OrderBy(text => text)
            .Append($"{Race.Clock.Phase} {Race.Clock.SecondsInPhase} {Time.time}").ToArray();

        static VisualElement Menu => TestScene.Screen.Q("pause-menu");

        static string[] Options => TestScene.AllShown("pause-option");

        static string Selected => TestScene.Screen.Query<Label>("pause-option").Where(option => TestScene.IsShown(option) && option.ClassListContains("selected")).First()?.text;
    }
}
