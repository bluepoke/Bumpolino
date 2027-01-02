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
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>From the menu into a Race and back, with virtual gamepads and a keyboard, in real time.</summary>
    public class MenuTests
    {
        const int Lines = 1080;

        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad[] gamepads;
        Keyboard keyboard;
        PanelSettings settings;
        RenderTexture screen;

        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            devices.Setup();
            gamepads = Enumerable.Range(0, 3).Select(_ => InputSystem.AddDevice<Gamepad>()).ToArray();
            keyboard = InputSystem.AddDevice<Keyboard>();
            RaceSetup.Current = null;
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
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
        public IEnumerator Two_gamepads_and_a_shared_keyboard_bring_four_Players_into_the_Race()
        {
            yield return Choose("Race", ("Bots", "None"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.enterKey, gamepads[1].startButton, keyboard.spaceKey);
            Assert.That(Joined, Is.EqualTo(4));
            yield return Tap(keyboard.rightArrowKey, gamepads[1].dpad.down);
            var chosen = Vehicles().Select(LookOf).ToArray();
            Assert.That(chosen.Select(look => look.marker).Distinct().Count(), Is.EqualTo(4), "each has their own Player Marker");

            yield return Tap(gamepads[0].buttonSouth, keyboard.enterKey, gamepads[1].startButton, keyboard.spaceKey);
            yield return StartRace(gamepads[0].buttonSouth);

            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(Players.Select(LookOf), Is.EqualTo(chosen));
            Assert.That(race.Standings, Is.EqualTo(Players));
            TestScene.StartRace(race);
            yield return AssertDrivesAlone(0, gamepads[0].rightTrigger);
            yield return AssertDrivesAlone(1, keyboard.upArrowKey);
            yield return AssertDrivesAlone(2, gamepads[1].rightTrigger);
            yield return AssertDrivesAlone(3, keyboard.wKey);
        }

        [UnityTest]
        public IEnumerator Nobody_joins_twice_and_a_fifth_Player_finds_no_room()
        {
            yield return Choose("Race");
            Assert.That(Joined, Is.Zero);
            Assert.That(TestScene.Shown("hint"), Does.Contain("Space").And.Contain("Enter"));
            Assert.That(TestScene.AllShown("join").Length, Is.EqualTo(4));

            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(Joined, Is.EqualTo(2));

            yield return Tap(gamepads[2].buttonSouth, keyboard.spaceKey, keyboard.enterKey);
            Assert.That(Joined, Is.EqualTo(4));
            Assert.That(TestScene.AllShown("join"), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Everybody_chooses_one_of_all_Vehicle_Models_for_themselves()
        {
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            var first = Vehicles()[0].Model;
            var seen = new List<VehicleModel> { Vehicles()[1].Model };
            for (var i = 1; i < TestScene.VehicleModels.Length; i++)
            {
                yield return Tap(keyboard.dKey);
                seen.Add(Vehicles()[1].Model);
                Assert.That(TestScene.AllShown("vehicle")[1], Does.Contain(seen.Last().name).IgnoreCase);
            }
            Assert.That(seen.Select(model => model.name), Is.EquivalentTo(TestScene.VehicleModels));
            Assert.That(Vehicles()[0].Model, Is.EqualTo(first), "only their own");

            yield return Tap(keyboard.dKey);
            Assert.That(Vehicles()[1].Model, Is.EqualTo(seen.First()), "starts over");
            yield return Tap(keyboard.aKey);
            Assert.That(Vehicles()[1].Model, Is.EqualTo(seen.Last()), "and back again");
        }

        [UnityTest]
        public IEnumerator Every_Vehicle_stands_on_all_its_wheels_while_it_is_chosen()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey);
            foreach (var _ in TestScene.VehicleModels)
            {
                yield return Tap(keyboard.dKey);
                var vehicle = Vehicles()[0];
                foreach (var tyre in vehicle.GetComponentsInChildren<MeshRenderer>().Where(part => part.name == "Tyre"))
                    Assert.That(tyre.bounds.min.y, Is.Zero.Within(0.03f), $"{tyre.transform.parent.name} of the {vehicle.Model.name}");
            }
        }

        [UnityTest]
        public IEnumerator Player_Markers_that_others_have_are_left_out()
        {
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth, keyboard.spaceKey);
            var taken = Vehicles().Take(2).Select(LookOf).Select(look => look.marker).ToArray();
            foreach (var (button, back) in new[] { (keyboard.sKey, keyboard.wKey), (keyboard.wKey, keyboard.sKey) })
            {
                var seen = new List<PlayerMarker>();
                for (var i = 0; i < 6; i++)
                {
                    seen.Add(LookOf(Vehicles()[2]).marker);
                    yield return Tap(button);
                }
                Assert.That(seen.Distinct().Count(), Is.EqualTo(6), "all that are free");
                Assert.That(seen.Intersect(taken), Is.Empty);
                Assert.That(LookOf(Vehicles()[2]).marker, Is.EqualTo(seen[0]), "starts over");
                yield return Tap(back);
                Assert.That(LookOf(Vehicles()[2]).marker, Is.EqualTo(seen.Last()));
                yield return Tap(button);
            }
        }

        [UnityTest]
        public IEnumerator Whoever_is_ready_can_think_again_and_leave()
        {
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
            var chosen = Vehicles()[1].Model;
            yield return Tap(keyboard.dKey);
            Assert.That(Vehicles()[1].Model, Is.EqualTo(chosen), "is settled");
            Assert.That(TestScene.AllShown("ready").Length, Is.EqualTo(1));
            Assert.That(Step, Is.EqualTo("3 Players"), "waits for the other one");

            yield return Tap(keyboard.escapeKey);
            Assert.That(TestScene.AllShown("ready"), Is.Empty);
            yield return Tap(keyboard.escapeKey);
            Assert.That(Joined, Is.EqualTo(1));

            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(Step, Is.EqualTo("4 Start"));
            yield return Tap(gamepads[0].buttonEast);
            Assert.That(Step, Is.EqualTo("3 Players"));
            Assert.That(Joined, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator A_late_Player_can_still_join_while_the_others_set_up_the_Race()
        {
            yield return Choose("Race");
            yield return JoinAlone();
            Assert.That(Step, Is.EqualTo("4 Start"));
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(Joined, Is.EqualTo(2));
            Assert.That(Step, Is.EqualTo("3 Players"), "the new one has to choose first");
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(Step, Is.EqualTo("4 Start"), "the first one is still ready");
        }

        [UnityTest]
        public IEnumerator A_stick_pushed_at_an_angle_only_does_one_thing()
        {
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth);
            var before = LookOf(Vehicles()[0]);
            devices.Set(gamepads[0].leftStick, new Vector2(0.8f, -0.6f), queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(LookOf(Vehicles()[0]).model, Is.Not.EqualTo(before.model));
            Assert.That(LookOf(Vehicles()[0]).marker, Is.EqualTo(before.marker));
        }

        [UnityTest]
        public IEnumerator Whoever_has_no_gamepad_any_more_is_left_out_when_the_others_race_again()
        {
            yield return Choose("Race", ("Laps", "1"), ("Bots", "None"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return StartRace(keyboard.spaceKey);
            yield return FinishRace();
            InputSystem.RemoveDevice(gamepads[0]);
            yield return WaitForQuestion();
            yield return SkipAwards(keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<Race>().Clock.Phase, Is.EqualTo(RacePhase.Gathering));
            Assert.That(Players.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator A_Player_whose_gamepad_is_unplugged_makes_room()
        {
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            InputSystem.RemoveDevice(gamepads[0]);
            yield return null;
            yield return null;
            Assert.That(Joined, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Every_way_to_play_leads_step_by_step_to_its_start_and_back_again(
            [Values("Race", "Derby", "Autoball", "Knockout")] string contest, [Values(0, 1, 2)] int device)
        {
            var (up, down, left, right, confirm, back) = ButtonsOf(device);
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "Race", "Derby", "Autoball", "Knockout", "LAN game", "Internet game", "Preferences", "Help", "Quit" }));
            Assert.That(TestScene.AllShown("about").Length, Is.EqualTo(4), "a sentence about each contest");
            Assert.That(TestScene.Screen.Query("tile-picture").ToList().Select(picture => picture.resolvedStyle.backgroundImage.texture), Is.Unique.And.None.Null);
            Assert.That((Selected, Step), Is.EqualTo(("Race", "1 Mode")));
            while (Selected != contest) yield return Push(right);
            yield return Push(confirm);

            Assert.That(Step, Is.EqualTo("2 Options"));
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(contest switch
            {
                "Race" => new[] { "Cup", "Track", "Weather", "Laps", "Bots", "Refuelling", "Continue" },
                "Derby" => new[] { "Cup", "Arena", "Weather", "Bots", "Continue" },
                "Autoball" => new[] { "Weather", "Bots", "Continue" },
                _ => new[] { "Track", "Weather", "Bots", "Continue" }
            }));
            Assert.That(Selected, Is.EqualTo("Continue"), "one more press is enough");
            while (Selected != "Weather") yield return Push(up);
            yield return Push(right);
            Assert.That(ValueOf("Weather"), Is.EqualTo("< Rain >"));
            while (Selected != "Continue") yield return Push(down);
            yield return Push(confirm);

            Assert.That((Step, Joined), Is.EqualTo(("3 Players", 0)), "nobody has joined by it");
            yield return Push(confirm);
            Assert.That(Joined, Is.EqualTo(1));
            yield return Push(right);
            var chosen = LookOf(Vehicles()[0]);
            yield return Push(confirm);

            Assert.That((Step, Selected), Is.EqualTo(("4 Start", contest == "Autoball" ? "Start Autoball" : $"Start the {contest}")));
            Assert.That(TestScene.Shown("summary-contest"), Is.EqualTo(contest));
            Assert.That(TestScene.Shown("summary-options"), Does.Contain("Rain").And.Contain("Bots: Medium"));
            Assert.That(TestScene.AllShown("caption").Contains("Team of Player 1"), Is.EqualTo(contest == "Autoball"));

            yield return Push(back);
            Assert.That((Step, Joined, TestScene.AllShown("ready").Length), Is.EqualTo(("3 Players", 1, 0)));
            yield return Push(back);
            Assert.That((Step, Selected, ValueOf("Weather")), Is.EqualTo(("2 Options", "Continue", "< Rain >")));
            yield return Push(back);
            Assert.That((Step, Selected), Is.EqualTo(("1 Mode", contest)));
            yield return Tap(confirm, confirm);
            Assert.That(LookOf(Vehicles()[0]), Is.EqualTo(chosen), "nothing is lost");
            yield return Tap(confirm, confirm);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<Contest>().Kind.ToString(), Is.EqualTo(contest));
        }

        (ButtonControl up, ButtonControl down, ButtonControl left, ButtonControl right, ButtonControl confirm, ButtonControl back) ButtonsOf(int device) => device switch
        {
            0 => (gamepads[0].leftStick.up, gamepads[0].leftStick.down, gamepads[0].leftStick.left, gamepads[0].leftStick.right, gamepads[0].buttonSouth, gamepads[0].buttonEast),
            1 => (keyboard.wKey, keyboard.sKey, keyboard.aKey, keyboard.dKey, keyboard.spaceKey, keyboard.escapeKey),
            _ => (keyboard.upArrowKey, keyboard.downArrowKey, keyboard.leftArrowKey, keyboard.rightArrowKey, keyboard.enterKey, keyboard.backspaceKey)
        };

        [UnityTest]
        public IEnumerator Gamepad_and_both_halves_of_the_keyboard_reach_everything([Values(0, 1, 2)] int device)
        {
            var (up, down, left, right, confirm, _) = ButtonsOf(device);
            var tiles = TestScene.AllShown("caption");
            foreach (var next in new[] { "Derby", "Autoball", "Knockout", "Race" })
            {
                yield return Push(right);
                Assert.That(Selected, Is.EqualTo(next));
            }
            yield return Push(down);
            Assert.That(Selected, Is.EqualTo("LAN game"), "the one below");
            yield return Push(left);
            Assert.That(Selected, Is.EqualTo("Quit"));
            yield return Push(up);
            Assert.That(Selected, Is.EqualTo("Knockout"), "the one above");
            yield return Push(up);
            Assert.That(Selected, Is.EqualTo("Quit"));
            foreach (var next in tiles.Skip(4))
            {
                yield return Push(right);
                Assert.That(Selected, Is.EqualTo(next));
            }
            yield return Tap(right, up, confirm);

            var options = TestScene.AllShown("caption");
            Assert.That(options, Has.Length.EqualTo(7));
            foreach (var option in options)
            {
                yield return Push(down);
                Assert.That(Selected, Is.EqualTo(option));
            }
            for (var i = 0; i < 3; i++) yield return Push(up);
            Assert.That(Selected, Is.EqualTo("Laps"));
            yield return Push(right);
            Assert.That(ValueOf("Laps"), Is.EqualTo("< 6 >"));
            yield return Push(left);
            yield return Push(left);
            Assert.That(ValueOf("Laps"), Is.EqualTo("< 4 >"));
        }

        [UnityTest]
        public IEnumerator Everything_that_is_up_to_the_PC_is_on_a_page_of_its_own_that_every_device_reaches([Values(0, 1, 2)] int device)
        {
            var (_, down, _, right, confirm, back) = ButtonsOf(device);
            yield return Push(down);
            for (var i = 0; i < 5 && Selected != "Preferences"; i++) yield return Push(right);
            yield return Push(confirm);
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "Music", "Sounds", "Language", "Resolution", "Graphics quality", "Screen shake", "Rumble", "Highlights", "Back" }));
            foreach (var preference in TestScene.AllShown("caption").SkipLast(1))
            {
                Assert.That(Selected, Is.EqualTo(preference));
                yield return Push(down);
            }
            yield return Push(down);
            Assert.That(Selected, Is.EqualTo("Music"));
            yield return Push(right);
            Assert.That(ValueOf("Music"), Is.EqualTo("< 9 >"));
            Assert.That(GameOptions.Load().MusicVolume, Is.EqualTo(9), "at once");

            yield return Push(back);
            Assert.That(Selected, Is.EqualTo("Preferences"));
            yield return Push(confirm);
            for (var i = 0; i < 20 && Selected != "Back"; i++) yield return Push(down);
            yield return Push(confirm);
            Assert.That(Selected, Is.EqualTo("Preferences"));
            Assert.That(Vehicles(), Is.Empty, "nobody has joined");
        }

        [UnityTest]
        public IEnumerator Nobody_joins_while_somebody_changes_the_Preferences()
        {
            yield return OpenPreferences();
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(ValueOf("Music"), Is.EqualTo("< 9 >"), "everybody can change them");
            Assert.That(Vehicles(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator The_Preferences_can_be_read_from_the_sofa(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language, [Values] bool isInLobby)
        {
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            if (isInLobby)
            {
                game.Others = Everybody(7);
                game.SetByHost = new GameOptions { Track = "RaceCircuit" };
                game.IsIn = true;
                yield return null;
            }
            if (isInLobby) yield return JoinAlone();
            yield return OpenPreferences();
            Assert.That(TestScene.AllShown("caption").Contains(Texts.Get("menu.language")), Is.EqualTo(!isInLobby), "the same for a network game as long as it lasts");
            yield return AssertReadable(screenShape);
        }

        [UnityTest]
        public IEnumerator The_Race_is_as_it_was_set_up()
        {
            yield return Choose("Race", ("Track", "City"), ("Weather", "Rain"), ("Laps", "2"), ("Bots", "Hard"), ("Refuelling", "Off"));
            yield return JoinAlone();
            yield return StartRace(keyboard.spaceKey);

            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("City"));
            Assert.That(race.Track.Weather, Is.EqualTo(Weather.Rain));
            Assert.That(race.Configuration.Laps, Is.EqualTo(2));
            Assert.That(race.HasRefuelling, Is.False);
            Assert.That(Object.FindAnyObjectByType<Bots>().Choice, Is.EqualTo(BotChoice.Hard));
            while (race.Clock.Phase == RacePhase.Gathering) race.Step(0.5f);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(race.Standings.Count, Is.EqualTo(8));
            Assert.That(race.Standings.Select(vehicle => LookOf(vehicle).marker).Distinct().Count(), Is.EqualTo(8), "Bots take the other Player Markers");
        }

        [UnityTest]
        public IEnumerator A_Derby_is_as_it_was_set_up([Values("Scrapyard", "Bumper cars")] string arena)
        {
            yield return Choose("Derby", ("Arena", arena), ("Bots", "Hard"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return StartRace(keyboard.spaceKey);

            var derby = Object.FindAnyObjectByType<Derby>();
            Assert.That(Players.Count, Is.EqualTo(2));
            yield return LetBotsIn();
            Assert.That(derby.Standings.Count, Is.EqualTo(8), "Bots fill the other places");
            TestScene.WaitForGreen(derby);
            derby.Step(200f);
            derby.Step(TestScene.DeltaTime);
            yield return null;
            Assert.That(derby.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return WaitForQuestion();
            yield return SkipAwards(keyboard.spaceKey);
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Another Derby"));
            yield return Tap(keyboard.spaceKey);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<Derby>(), Is.Not.SameAs(derby).And.Not.Null);
        }

        [UnityTest]
        public IEnumerator Autoball_is_played_in_the_stadium_and_never_as_a_Cup()
        {
            yield return Choose("Race", ("Cup", "On"));
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            yield return Choose("Autoball", ("Bots", "Hard"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return StartRace(keyboard.spaceKey);

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Stadium"));
            var autoball = Object.FindAnyObjectByType<Autoball>();
            Assert.That(Players.Count, Is.EqualTo(2));
            yield return LetBotsIn(4);
            TestScene.WaitForGreen(autoball);
            autoball.Accept(new AutoballGame { SecondsPlayed = AutoballRules.SecondsOfGame - 0.01f, GoalsOfDots = 2 });
            autoball.Step(TestScene.DeltaTime);
            yield return null;
            Assert.That(autoball.Clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(TestScene.Shown("clock"), Is.EqualTo("Stripes 0 : 2 Dots\nDots win!"));
            yield return WaitForQuestion();
            Assert.That(TestScene.AllShown("heading"), Is.EqualTo(new[] { "Dots win!" }));
            yield return SkipAwards(keyboard.spaceKey);
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Another game"));
            yield return Tap(keyboard.spaceKey);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<Autoball>(), Is.Not.SameAs(autoball).And.Not.Null);
        }

        [UnityTest]
        public IEnumerator Everybody_can_change_their_Team_and_without_Bots_nobody_may_be_missing_in_one()
        {
            yield return Choose("Autoball");
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            Assert.That((ValueOf("Team of Player 1"), ValueOf("Team of Player 2")), Is.EqualTo(("< Stripes >", "< Dots >")));
            yield return SetUp("Team of Player 1", "Dots");
            Assert.That(TestScene.Shown("notice"), Is.Empty, "Bots make up for it");
            yield return Times(3, gamepads[0].buttonEast);
            yield return Choose("Autoball", ("Bots", "None"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            Assert.That(ValueOf("Team of Player 1"), Is.EqualTo("< Dots >"), "nothing is lost on the way back");
            Assert.That(TestScene.Shown("notice"), Does.StartWith("Without Bots both Teams need a Player"));
            yield return Select("Start Autoball");
            yield return Tap(keyboard.spaceKey);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Menu"));

            yield return SetUp("Team of Player 2", "Stripes");
            Assert.That(TestScene.Shown("notice"), Is.Empty);
            yield return StartRace(keyboard.spaceKey);
            var autoball = Object.FindAnyObjectByType<Autoball>();
            Assert.That(Players.Select(autoball.TeamOf), Is.EqualTo(new[] { Team.Dots, Team.Stripes }));
            foreach (var vehicle in Players) Assert.That(vehicle.transform.position.x > autoball.Arena.Middle.x, Is.EqualTo(autoball.TeamOf(vehicle) == Team.Dots), "in their own half");
        }

        [UnityTest]
        public IEnumerator Two_Players_of_the_same_Team_play_against_Bots()
        {
            yield return Choose("Autoball");
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return SetUp("Team of Player 2", "Stripes");
            yield return StartRace(keyboard.spaceKey);
            yield return LetBotsIn(4);
            var autoball = Object.FindAnyObjectByType<Autoball>();
            Assert.That(Players.Select(autoball.TeamOf), Is.All.EqualTo(Team.Stripes));
            Assert.That(autoball.Standings.Count(vehicle => autoball.TeamOf(vehicle) == Team.Dots), Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator The_Lobby_shows_the_Teams_and_says_why_Autoball_can_not_be_started([Values(16f / 9f, 4f / 3f)] float screenShape, [Values("English", "German")] string language)
        {
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            game.Others = Everybody(3);
            for (var i = 0; i < 3; i++) game.Others[i].Team = Team.Stripes;
            game.SetByHost = new GameOptions { Contest = ContestKind.Autoball, Track = "RaceCircuit" };
            game.IsIn = game.IsHere = true;
            yield return null;
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo(Texts.Get("menu.problem.TooManyInTeam")));
            yield return StartInVain();
            yield return AssertReadable(screenShape);

            game.Others[2].Team = Team.Dots;
            yield return null;
            Assert.That(TestScene.Shown("notice"), Is.Empty);
            var pennants = TestScene.Screen.Query("team").Where(TestScene.IsShown).ToList();
            Assert.That(pennants.Select(pennant => pennant.ClassListContains("dots")), Is.EqualTo(new[] { false, false, true, true }));

            game.Others = Everybody(6);
            for (var i = 0; i < 6; i++) game.Others[i].Team = (Team)(i % 2);
            yield return null;
            Assert.That(TestScene.Shown("notice"), Is.EqualTo(Texts.Get("menu.problem.TooManyPlayers")));
            yield return StartInVain();
            yield return AssertReadable(screenShape);
            game.SetByHost.Contest = ContestKind.Race;
            yield return null;
            Assert.That(TestScene.Shown("notice"), Is.Empty);
            Assert.That(TestScene.Screen.Query("team").Where(TestScene.IsShown).ToList(), Is.Empty);

            IEnumerator StartInVain()
            {
                yield return Select(Texts.Get("contest.Autoball.start"));
                yield return Tap(keyboard.spaceKey);
                Assert.That(game.StartedRaces, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator Quitting_closes_the_game_and_starts_no_Race()
        {
            var usual = MainMenu.Quit;
            var closed = 0;
            MainMenu.Quit = () => closed++;
            try
            {
                yield return SelectTile("Quit");
                Assert.That(closed, Is.Zero, "only when it is confirmed");
                yield return Tap(keyboard.spaceKey);
                Assert.That(closed, Is.EqualTo(1));
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Menu"));
            }
            finally { MainMenu.Quit = usual; }
        }

        [UnityTest]
        public IEnumerator The_help_can_be_read_with_every_device([Values(0, 1, 2)] int device)
        {
            var (_, down, left, right, confirm, back) = ButtonsOf(device);
            yield return Push(down);
            for (var i = 0; i < 5 && Selected != "Help"; i++) yield return Push(right);
            var before = JsonUtility.ToJson(GameOptions.Load());

            yield return Push(confirm);
            Assert.That(HelpPage, Is.EqualTo("< Controls >"));
            Assert.That(TestScene.AllShown("caption"), Is.Empty);
            yield return Push(right);
            Assert.That(HelpPage, Is.EqualTo("< Power-Ups >"));
            yield return Push(left);
            yield return Push(left);
            Assert.That(HelpPage, Is.EqualTo("< Autoball >"));
            yield return Push(left);
            Assert.That(HelpPage, Is.EqualTo("< Knockout >"));
            yield return Push(left);
            Assert.That(HelpPage, Is.EqualTo("< Derby >"));
            yield return Push(back);
            Assert.That(HelpPage, Is.Empty);
            Assert.That(Selected, Is.EqualTo("Help"));

            for (var i = 0; i < 8; i++) yield return Push(confirm);
            Assert.That(HelpPage, Is.Empty, "confirming leads through all pages and out again");
            Assert.That(JsonUtility.ToJson(GameOptions.Load()), Is.EqualTo(before));
            Assert.That((Step, Vehicles().Length), Is.EqualTo(("1 Mode", 0)), "nobody has joined");
        }

        [UnityTest]
        public IEnumerator Nobody_joins_while_somebody_reads_the_help()
        {
            yield return OpenHelp();
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(HelpPage, Is.EqualTo("< Power-Ups >"), "everybody can turn the pages");
            yield return Tap(keyboard.escapeKey);
            Assert.That(Vehicles(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator The_help_shows_the_keys_that_the_game_uses()
        {
            var handbrake = ActionsOfGame().FindAction("Driving/Handbrake");
            handbrake.ApplyBindingOverride("<Keyboard>/f", group: "Keyboard Left");
            yield return OpenHelp();
            handbrake.RemoveAllBindingOverrides();
            var lines = TestScene.Screen.Query("help-line").ToList().Select(line => string.Join(" ", line.Query<Label>("help-key").ToList().Select(key => key.text))).ToArray();
            Assert.That(lines, Is.EqualTo(new[] { "", "A D Left Right Left stick", "W Up Right trigger", "S Down Left trigger", "F Right Ctrl X", "E Enter A", "Esc Esc Start" }));
        }

        [UnityTest]
        public IEnumerator The_help_shows_every_Power_Up_with_its_symbol()
        {
            yield return OpenHelp();
            yield return Tap(keyboard.dKey);
            Assert.That(TestScene.AllShown("help-name"), Is.EqualTo(new[] { "Turbo", "Oil Slick", "Shield", "Giant Car", "Jump Spring", "Boxing Glove", "Magnet", "Bee Swarm", "Scare Horn", "Swap" }));
            var symbols = TestScene.Screen.Query("help-symbol").ToList().Select(symbol => symbol.resolvedStyle.backgroundImage.texture).ToArray();
            Assert.That(symbols.Distinct().Count(), Is.EqualTo(System.Enum.GetValues(typeof(PowerUp)).Length - 1));
            Assert.That(symbols, Has.None.Null);
        }

        [UnityTest]
        public IEnumerator The_help_describes_every_Vehicle_Model()
        {
            yield return OpenHelp();
            yield return Tap(keyboard.dKey);
            yield return Tap(keyboard.dKey);
            Assert.That(HelpPage, Is.EqualTo("< Vehicles >"));
            Assert.That(TestScene.AllShown("help-name"), Is.EqualTo(new[] { "Buggy", "Mini", "Pickup", "Sports car", "Bumper Car", "Tractor", "Ice cream van", "Fire engine" }));
        }

        [UnityTest]
        public IEnumerator The_help_is_easy_to_read_on_every_screen([Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language)
        {
            Texts.Language = language;
            UseScreen(screenShape);
            yield return OpenHelp();
            for (var page = 0; page < 7; page++)
            {
                yield return AssertReadable(screenShape);
                foreach (var kind in new[] { "help-card", "help-power-up", "help-vehicle", "help-line" }) AssertLabelsStayOnTheirPlates(kind);
                var plates = TestScene.Screen.Query("help-vehicle").ToList();
                if (page == 2) Assert.That(plates.Count, Is.EqualTo(TestScene.VehicleModels.Length));
                var room = TestScene.Screen.Q("help-page").worldBound;
                foreach (var plate in plates) Assert.That(plate.worldBound.yMin >= room.yMin - 0.5f && plate.worldBound.yMax <= room.yMax + 0.5f, "between the heading and the dots");
                yield return Tap(keyboard.dKey);
            }
        }

        [UnityTest]
        public IEnumerator A_guest_can_read_the_help_in_the_lobby()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(2);
            game.SetByHost = new GameOptions { Track = "RaceCircuit" };
            game.IsIn = true;
            yield return null;
            yield return OpenHelp();
            Assert.That(HelpPage, Is.EqualTo("< Controls >"));
            Assert.That(game.Players.All(player => player.IsReady), Is.True, "nobody has to wait for them");
            yield return Tap(keyboard.escapeKey);
            Assert.That(game.IsIn, Is.True);
            Assert.That(TestScene.AllShown("lobby-player-name").Length, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator Without_Bots_the_Players_are_among_themselves()
        {
            yield return Choose("Race", ("Bots", "None"));
            yield return JoinAlone();
            yield return StartRace(keyboard.spaceKey);
            var race = Object.FindAnyObjectByType<Race>();
            TestScene.WaitForGreen(race);
            yield return new WaitForFixedUpdate();
            Assert.That(race.Standings.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Options_and_choices_are_remembered_after_a_restart()
        {
            yield return OpenPreferences();
            yield return SetUp("Screen shake", "Off");
            yield return SetUp("Rumble", "Off");
            yield return SetUp("Highlights", "Off");
            yield return SetUp("Music", "4");
            yield return SetUp("Sounds", "9");
            yield return SetUp("Resolution", "1280 × 720");
            yield return Tap(keyboard.escapeKey);
            yield return Choose("Race", ("Weather", "Random"), ("Laps", "7"), ("Bots", "None"), ("Refuelling", "Off"));
            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.dKey);
            yield return Tap(keyboard.sKey);
            var chosen = LookOf(Vehicles()[0]);
            yield return Times(3, keyboard.escapeKey);
            yield return OpenPreferences();
            yield return SetUp("Language", "Deutsch");
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            yield return Choose("Rennen");
            yield return Tap(keyboard.spaceKey, keyboard.dKey, keyboard.sKey, keyboard.spaceKey);
            yield return StartRace(keyboard.spaceKey);

            // What a new start of the game knows nothing of any more.
            RaceSetup.Current = null;
            Texts.Language = "English";
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            Texts.Language = GameOptions.Load().Language;
            Assert.That(Vehicles(), Is.Empty);
            yield return Tap(keyboard.spaceKey);
            Assert.That(TestScene.AllShown("value"), Is.EqualTo(new[] { "< Aus >", "< Rennstrecke >", "< Zufällig >", "< 7 >", "< Keine >", "< Aus >" }));
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey);
            Assert.That(LookOf(Vehicles()[0]), Is.EqualTo(chosen));
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            yield return OpenPreferences();
            Assert.That(TestScene.AllShown("value"), Is.EqualTo(new[] { "< 4 >", "< 9 >", "< Deutsch >", "< 1280 × 720 >", "< Hoch >", "< Aus >", "< Aus >", "< Aus >" }));
        }

        [UnityTest]
        public IEnumerator Only_two_Players_on_this_PC_can_split_the_screen_and_swap_the_halves()
        {
            yield return Choose("Race");
            yield return JoinAlone();
            Assert.That(TestScene.AllShown("caption"), Has.No.Member("Left | right half"));

            yield return Tap(keyboard.enterKey, keyboard.enterKey);
            Assert.That(ValueOf("View"), Is.EqualTo("< Shared Zoom >"), "as long as nobody has changed it");
            Assert.That(TestScene.AllShown("caption"), Has.No.Member("Left | right half"));
            yield return SetUp("View", "Split Screen");
            Assert.That(ValueOf("Left | right half"), Is.EqualTo("< Player 1 | Player 2 >"));
            yield return SetUp("Left | right half", "Player 2 | Player 1");

            foreach (var gamepad in gamepads.Take(2))
            {
                yield return Tap(gamepad.buttonSouth, gamepad.buttonSouth);
                Assert.That(TestScene.AllShown("caption"), Has.No.Member("View"));
                Assert.That(TestScene.AllShown("caption"), Has.No.Member("Left | right half"));
            }

            RaceSetup.Current = null;
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey, keyboard.enterKey, keyboard.spaceKey, keyboard.enterKey);
            Assert.That(ValueOf("View"), Is.EqualTo("< Split Screen >"), "remembered");
            Assert.That(ValueOf("Left | right half"), Is.EqualTo("< Player 2 | Player 1 >"), "remembered");
        }

        [UnityTest]
        public IEnumerator A_Player_who_is_alone_on_this_PC_can_choose_the_Chase_View_for_a_Race_or_a_Knockout([Values("Race", "Knockout")] string contest)
        {
            yield return Choose(contest);
            yield return JoinAlone();
            Assert.That(ValueOf("View"), Is.EqualTo("< Shared Zoom >"), "as long as nobody has changed it");
            yield return SetUp("View", "Chase View");
            Assert.That(TestScene.AllShown("caption"), Has.No.Member("Left | right half"));
            yield return Tap(keyboard.enterKey, keyboard.enterKey);
            Assert.That(ValueOf("View"), Is.EqualTo("< Shared Zoom >"), "two Players choose something else");

            RaceSetup.Current = null;
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            yield return Choose(contest);
            yield return JoinAlone();
            Assert.That(ValueOf("View"), Is.EqualTo("< Chase View >"), "remembered");
            Assert.That(GameOptions.Load().HasSplitScreen, Is.False);
        }

        [UnityTest]
        public IEnumerator Nobody_can_choose_the_Chase_View_where_there_is_no_road([Values("Derby", "Autoball")] string contest)
        {
            new GameOptions { HasChaseView = true }.Save();
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            yield return Choose(contest);
            yield return JoinAlone();
            Assert.That(TestScene.AllShown("caption"), Has.No.Member("View"));
        }

        [UnityTest]
        public IEnumerator A_Player_who_is_the_only_guest_on_a_PC_chooses_the_view_without_the_others()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(1);
            game.SetByHost = new GameOptions { Track = "RaceCircuit" };
            game.IsIn = true;
            yield return null;
            yield return JoinAlone();
            yield return SetUp("View", "Chase View");
            Assert.That(GameOptions.Load().HasChaseView, Is.True);
            Assert.That(game.SetByHost.HasChaseView, Is.False);
        }

        [UnityTest]
        public IEnumerator Two_Players_who_are_guests_choose_their_view_themselves()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(2);
            game.SetByHost = new GameOptions { Track = "RaceCircuit" };
            game.IsIn = true;
            // Until the menu knows which Player Markers the others have.
            yield return null;
            yield return Tap(keyboard.spaceKey, keyboard.enterKey, keyboard.spaceKey, keyboard.enterKey);
            yield return SetUp("View", "Split Screen");
            Assert.That(GameOptions.Load().HasSplitScreen, Is.True);
            Assert.That(game.SetByHost.HasSplitScreen, Is.False);
            Assert.That(ValueOf("Left | right half"), Is.EqualTo("< Player 3 | Player 4 >"), "as in the lobby");
        }

        [UnityTest]
        public IEnumerator The_options_for_two_Players_fit_on_the_screen(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language, [Values] bool isInLobby)
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            if (isInLobby)
            {
                game.Others = Everybody(6);
                game.SetByHost = new GameOptions { Track = "RaceCircuit" };
                game.IsIn = game.IsHere = true;
                yield return null;
            }
            else yield return Choose(Texts.Get("contest.Race"));
            yield return Tap(keyboard.spaceKey, keyboard.enterKey, keyboard.spaceKey, keyboard.enterKey);
            Assert.That(TestScene.AllShown("caption"), Has.Member(Texts.Get("menu.halves")));
            yield return AssertReadable(screenShape);
        }

        [UnityTest]
        public IEnumerator The_language_changes_in_the_menu_and_in_the_Race()
        {
            var english = AllTexts();
            yield return OpenPreferences();
            english = english.Concat(AllTexts()).ToArray();
            yield return SetUp("Language", "Deutsch");
            var german = AllTexts();
            yield return Tap(keyboard.escapeKey);
            Assert.That(german.Concat(AllTexts()).Intersect(english), Is.SubsetOf(new[] { "Bumpolino", "Derby", "Autoball", "Knockout", "4 Start", "Highlights", "< 8 >", "< 10 >" }));

            yield return Choose("Rennen");
            yield return JoinAlone();
            yield return StartRace(keyboard.spaceKey);
            Assert.That(TestScene.Shown("lap"), Is.EqualTo("Runde 1/5"));
            Assert.That(TestScene.Shown("clock"), Does.StartWith("Das Rennen startet in"));
        }

        [UnityTest]
        public IEnumerator A_Cup_leads_over_all_Tracks_and_celebrates_the_winner()
        {
            yield return Choose("Race", ("Laps", "1"), ("Bots", "None"), ("Cup", "On"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            Assert.That(TestScene.Shown("summary-options"), Does.StartWith("Cup").And.Not.Contain("Race circuit"), "it is on all of them");
            yield return StartRace(keyboard.spaceKey);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("RaceCircuit"));
            Assert.That(TestScene.Shown("clock"), Is.EqualTo("Cup, Race 1 of 7\nThe Race starts in 3"));

            // A shorter one, to get to its end.
            var current = RaceSetup.Current;
            RaceSetup.Current = new RaceSetup(current.Players, current.Options, new Cup(new[] { "RaceCircuit", "City" }, 1));

            yield return FinishRace(winner: 0);
            Assert.That(OverallStandings(), Is.EqualTo(new[] { "1st, Player 1, +10, 10", "2nd, Player 2, +8, 8" }));
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
            yield return WaitForQuestion();
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Next Race"));

            // The last Race is set up while this Track is still there.
            yield return WaitForQuestion();
            current = RaceSetup.Current;
            RaceSetup.Current = new RaceSetup(current.Players, current.Options, new Cup(new[] { "City" }, 1));
            yield return null;
            yield return null;
            Assert.That(Object.FindAnyObjectByType<CupCeremony>().IsShowing, Is.False, "nobody has won yet");
            RaceSetup.Current = current;

            yield return Tap(gamepads[0].buttonSouth);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("City"));
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(Players.Select(race.CupPointsOf), Is.EqualTo(new[] { 10, 8 }));
            Assert.That(MetresBehindLine(race, Players[1]), Is.EqualTo(5f).Within(0.5f), "the last one starts at the front");
            Assert.That(MetresBehindLine(race, Players[0]), Is.EqualTo(10f).Within(0.5f), "on the place behind them");

            yield return FinishRace(winner: 1);
            Assert.That(OverallStandings(), Is.EqualTo(new[] { "1st, Player 2, +10, 18", "2nd, Player 1, +8, 18" }), "the last Race decides");
            yield return WaitForQuestion();
            Assert.That(TestScene.Shown("again"), Is.Empty, "the winner comes first");
            var ceremony = Object.FindAnyObjectByType<CupCeremony>();
            Assert.That(ceremony.IsShowing, Is.False, "the results can be read");

            yield return WaitForQuestion();
            Assert.That(ceremony.Winner, Is.SameAs(Players[1]));
            Assert.That(TestScene.Shown("winner"), Is.EqualTo("Player 2 wins the Cup!"));
            Assert.That(ceremony.GetComponentsInChildren<MarkerBearer>().Select(vehicle => vehicle.Marker), Is.EqualTo(new[] { 1, 0 }.Select(i => Players[i].GetComponent<MarkerBearer>().Marker)));
            Assert.That(TestScene.Shown("again"), Is.Empty, "and the Awards come second");
            yield return SkipAwards();
            Assert.That(TestScene.Shown("again"), Is.EqualTo("New Cup"));

            yield return Tap(gamepads[0].buttonSouth);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("RaceCircuit"));
            race = Object.FindAnyObjectByType<Race>();
            Assert.That(Players.Select(race.CupPointsOf), Is.All.Zero);
            Assert.That(RaceSetup.Current.Stage?.Race, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator A_Cup_of_Derbies_leads_through_all_Arenas_and_celebrates_the_winner()
        {
            yield return Choose("Derby", ("Bots", "None"), ("Cup", "On"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            Assert.That(TestScene.Shown("summary-options"), Does.StartWith("Cup").And.Not.Contain("Scrapyard"), "it is in all of them");
            yield return StartRace(keyboard.spaceKey);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Scrapyard"));
            Assert.That(TestScene.Shown("clock"), Is.EqualTo("Cup, Derby 1 of 2\nThe Derby starts in 3"));

            yield return FinishDerby(winner: 1);
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "1st, Player 2, Points: 5", "2nd, Player 1, Points: 0" }));
            Assert.That(OverallStandings(), Is.EqualTo(new[] { "1st, Player 2, +10, 10", "2nd, Player 1, +8, 8" }), "by position");
            yield return WaitForQuestion();
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Next Derby"));
            yield return Tap(gamepads[0].buttonSouth);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("BumperCarRink"));

            yield return FinishDerby(winner: 1);
            Assert.That(OverallStandings(), Is.EqualTo(new[] { "1st, Player 2, +10, 20", "2nd, Player 1, +8, 16" }));
            yield return WaitForQuestion();
            yield return WaitForQuestion();
            var ceremony = Object.FindAnyObjectByType<CupCeremony>();
            Assert.That(ceremony.Winner, Is.SameAs(Players[1]));
            Assert.That(TestScene.Shown("winner"), Is.EqualTo("Player 2 wins the Cup!"));
            yield return SkipAwards();
            Assert.That(TestScene.Shown("again"), Is.EqualTo("New Cup"));
            yield return Tap(gamepads[0].buttonSouth);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Scrapyard"));
            Assert.That(RaceSetup.Current.Stage?.Race, Is.EqualTo(1));
        }

        /// <summary>Gives one Player some points and lets the time run out.</summary>
        IEnumerator FinishDerby(int winner)
        {
            Physics.simulationMode = SimulationMode.Script;
            var derby = Object.FindAnyObjectByType<Derby>();
            TestScene.WaitForGreen(derby);
            derby.Accept(Players[winner], new DerbyScore { Points = 5, ReachedAt = 1f });
            derby.Step(TestScene.DeltaTime);
            derby.Step(200f);
            derby.Step(TestScene.DeltaTime);
            Assert.That(derby.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return null;
            yield return null;
        }

        [Test]
        public void What_was_chosen_in_version_2_is_still_known([Values] bool isDerby)
        {
            PlayerPrefs.SetString(GameOptions.Key, $"{{\"isCup\":true,\"isDerby\":{(isDerby ? "true" : "false")},\"track\":\"City\",\"arena\":\"Scrapyard\"}}");
            var options = GameOptions.Load();
            Assert.That((options.Contest, options.IsCup, options.Venue), Is.EqualTo(isDerby ? (ContestKind.Derby, true, "Scrapyard") : (ContestKind.Race, true, "City")));
            options.Contest = ContestKind.Race;
            options.Save();
            Assert.That(GameOptions.Load().Contest, Is.EqualTo(ContestKind.Race), "until something else is chosen");
        }

        [UnityTest]
        public IEnumerator Race_or_Derby_is_remembered_with_the_Track_and_the_Arena()
        {
            yield return Choose("Race", ("Track", "City"));
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            yield return Choose("Derby", ("Arena", "Bumper cars"));
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            Assert.That(Selected, Is.EqualTo("Derby"));
            yield return Tap(keyboard.spaceKey);
            Assert.That(ValueOf("Arena"), Is.EqualTo("< Bumper cars >"));
            yield return Tap(keyboard.escapeKey);
            yield return SelectTile("Race");
            yield return Tap(keyboard.spaceKey);
            Assert.That(ValueOf("Track"), Is.EqualTo("< City >"));
        }

        [UnityTest]
        public IEnumerator A_Knockout_has_a_Track_and_Weather_but_no_Cup_no_laps_to_choose_and_no_refuelling()
        {
            yield return Choose("Race", ("Laps", "9"), ("Cup", "On"));
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            yield return Choose("Knockout", ("Track", "City"), ("Weather", "Rain"), ("Bots", "Hard"));

            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            Assert.That(Selected, Is.EqualTo("Knockout"));
            yield return SelectTile("Race");
            yield return Tap(keyboard.spaceKey);
            Assert.That((ValueOf("Cup"), ValueOf("Laps")), Is.EqualTo(("< On >", "< 9 >")), "not forgotten");
            yield return Tap(keyboard.escapeKey);
            yield return Choose("Knockout");

            yield return JoinAlone();
            Assert.That(TestScene.Shown("summary-options"), Is.EqualTo("City  ·  Rain  ·  Bots: Hard"));
            yield return StartRace(keyboard.spaceKey);
            Assert.That(TestScene.Shown("clock"), Does.StartWith("The Knockout starts in"));
            yield return LetBotsIn();
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That((SceneManager.GetActiveScene().name, race.Kind, race.Laps, race.HasRefuelling), Is.EqualTo(("City", ContestKind.Knockout, 7, false)));
            Assert.That(race.Venue.Weather, Is.EqualTo(Weather.Rain));
            Assert.That(RaceSetup.Current.Stage, Is.Null);
        }

        [UnityTest]
        public IEnumerator Nobody_can_start_a_Knockout_alone_and_without_Bots_but_let_them_in_right_there()
        {
            yield return Choose("Knockout", ("Bots", "Mixed"));
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey);
            yield return Choose("Knockout", ("Bots", "None"));
            yield return JoinAlone();
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("A Knockout needs at least two Vehicles. Let Bots in"));
            Assert.That(Selected, Is.EqualTo("Let Bots in"));
            yield return Select("Start the Knockout");
            yield return Tap(keyboard.spaceKey);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Menu"));

            yield return Select("Let Bots in");
            yield return Tap(keyboard.spaceKey);
            Assert.That(TestScene.Shown("notice"), Is.Empty);
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "View", "Start the Knockout" }));
            Assert.That(TestScene.Shown("summary-options"), Does.EndWith("Bots: Mixed"), "as the last time");
            yield return StartRace(keyboard.spaceKey);
        }

        [UnityTest]
        public IEnumerator The_Lobby_says_why_a_Knockout_can_not_be_started([Values(16f / 9f, 4f / 3f)] float screenShape, [Values("English", "German")] string language)
        {
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            game.SetByHost = new GameOptions { Contest = ContestKind.Knockout, Track = "RaceCircuit", Bots = null };
            game.IsIn = game.IsHere = true;
            yield return null;
            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo(Texts.Get("menu.problem.TooFewVehicles")));
            yield return Select(Texts.Get("contest.Knockout.start"));
            yield return Tap(keyboard.spaceKey);
            Assert.That(game.StartedRaces, Is.Zero);
            yield return AssertReadable(screenShape);

            game.Others = Everybody(1);
            yield return null;
            Assert.That(TestScene.Shown("notice"), Is.Empty);
            yield return Tap(keyboard.spaceKey);
            Assert.That(game.StartedRaces, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Bots_keep_their_points_looks_names_and_levels_in_a_Cup()
        {
            yield return Choose("Race", ("Bots", "Mixed"), ("Laps", "1"), ("Cup", "On"));
            yield return JoinAlone();
            yield return StartRace(keyboard.spaceKey);
            yield return LetBotsIn();
            var levels = LevelsOfBots();
            Assert.That(levels.Distinct().Count(), Is.EqualTo(3));
            yield return FinishRace();
            var race = Object.FindAnyObjectByType<Race>();
            var before = race.CupStandings.ToDictionary(entry => LookOf(entry.vehicle), entry => entry.points);
            Assert.That(before.Values, Is.EqualTo(new[] { 10, 8, 6, 5, 4, 3, 2, 1 }));
            var names = race.Standings.ToDictionary(LookOf, race.NameOf);
            Assert.That(names.Values.Where(name => name != ""), Is.Unique.And.SubsetOf(Texts.BotNames));
            Assert.That(OverallStandings().Skip(1).Select(row => row.Split(", ")[1]), Is.EqualTo(race.CupStandings.Skip(1).Select(entry => race.NameOf(entry.vehicle))));

            yield return WaitForQuestion();
            yield return Tap(keyboard.spaceKey);
            yield return null;
            yield return LetBotsIn();
            race = Object.FindAnyObjectByType<Race>();
            Assert.That(race.Standings.ToDictionary(LookOf, race.CupPointsOf), Is.EquivalentTo(before));
            Assert.That(race.Standings.ToDictionary(LookOf, race.NameOf), Is.EquivalentTo(names));
            Assert.That(LevelsOfBots(), Is.EqualTo(levels));
            var grid = race.Standings.OrderBy(vehicle => MetresBehindLine(race, vehicle));
            Assert.That(grid.Select(race.CupPointsOf), Is.Ordered);
        }

        [UnityTest]
        public IEnumerator A_Bot_that_wins_the_Cup_is_celebrated_by_its_name()
        {
            yield return Choose("Race", ("Bots", "Easy"), ("Laps", "1"), ("Cup", "On"));
            yield return JoinAlone();
            yield return StartRace(keyboard.spaceKey);
            // The last Race of a Cup in which a Bot is far ahead.
            var cup = new Cup(new[] { "City", "City", "RaceCircuit" }, 1);
            for (var i = 0; i < 2; i++) cup.CountRace(new[] { "Bot 3" });
            new RaceSetup(RaceSetup.Current.Players, RaceSetup.Current.Options, cup).StartRace();
            yield return null;
            yield return null;
            yield return LetBotsIn();
            yield return FinishRace();
            var race = Object.FindAnyObjectByType<Race>();
            var winner = race.CupStandings[0].vehicle;
            Assert.That(race.PlayerNumberOf(winner), Is.Null);
            yield return WaitForQuestion();
            yield return WaitForQuestion();
            Assert.That(Texts.BotNames, Does.Contain(race.NameOf(winner)));
            Assert.That(TestScene.Shown("winner"), Is.EqualTo($"{race.NameOf(winner)} wins the Cup!"));
        }

        static BotLevel[] LevelsOfBots() => Object.FindAnyObjectByType<Bots>().Levels.ToArray();

        static float MetresBehindLine(Race race, Vehicle vehicle)
        {
            var line = race.Track.Checkpoints[0];
            return Vector3.Dot(line.Position - vehicle.transform.position, line.Forward);
        }

        static IEnumerator LetBotsIn(int vehicles = 8)
        {
            var race = Object.FindAnyObjectByType<Contest>();
            while (race.Clock.Phase == RacePhase.Gathering) race.Step(0.5f);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(race.Standings.Count, Is.EqualTo(vehicles));
        }

        static string[] OverallStandings() =>
            TestScene.Screen.Query("standing").ToList().Select(row => string.Join(", ", row.Query<Label>().ToList().Select(part => part.text))).ToArray();

        [UnityTest]
        public IEnumerator After_the_Race_the_same_Players_can_race_again_or_go_back_to_the_menu()
        {
            yield return Choose("Race", ("Laps", "1"), ("Bots", "None"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return Tap(keyboard.dKey);
            var chosen = Vehicles().Select(LookOf).ToArray();
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            yield return StartRace(keyboard.spaceKey);

            yield return FinishRace();
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
            var before = Object.FindAnyObjectByType<Race>();
            // The handbrake, which is still pressed from racing.
            yield return Tap(keyboard.spaceKey);
            Assert.That(Object.FindAnyObjectByType<Race>(), Is.SameAs(before), "the results are not skipped by accident");

            yield return WaitForQuestion();
            yield return SkipAwards();
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Race again"));
            yield return Tap(gamepads[0].buttonSouth);
            yield return null;
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(race, Is.Not.SameAs(before));
            Assert.That(race.Configuration.Laps, Is.EqualTo(1));
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Gathering));
            Assert.That(Players.Select(LookOf), Is.EqualTo(chosen));

            yield return FinishRace();
            yield return WaitForQuestion();
            yield return SkipAwards();
            yield return Tap(gamepads[0].dpad.right);
            yield return Tap(gamepads[0].buttonSouth);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Menu"));
            Assert.That((Step, Selected), Is.EqualTo(("1 Mode", "Race")));
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth);
            Assert.That((Step, Joined), Is.EqualTo(("3 Players", 2)), "nobody has to join again");
            Assert.That(Vehicles().Select(LookOf), Is.EqualTo(chosen));
            Assert.That(TestScene.AllShown("ready"), Is.Empty, "but they can choose something else");
        }

        [UnityTest]
        public IEnumerator Whoever_interrupts_a_Cup_comes_back_to_the_menu_and_can_race_afresh()
        {
            yield return Choose("Race", ("Bots", "None"), ("Cup", "On"));
            yield return JoinAlone();
            yield return StartRace(keyboard.spaceKey);
            var cup = RaceSetup.Current.Cup;
            yield return Tap(keyboard.escapeKey, keyboard.sKey, keyboard.sKey, keyboard.spaceKey);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Menu"));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(AudioListener.pause, Is.False);

            yield return Times(3, keyboard.spaceKey);
            yield return StartRace(keyboard.spaceKey);
            Assert.That(RaceSetup.Current.Cup, Is.Not.SameAs(cup));
            Assert.That(RaceSetup.Current.Stage?.Race, Is.EqualTo(1));
            var race = Object.FindAnyObjectByType<Race>();
            var seconds = race.Clock.SecondsInPhase;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(race.Clock.SecondsInPhase, Is.GreaterThan(seconds + 0.2f), "time passes again");
        }

        [UnityTest]
        public IEnumerator Starting_the_game_on_a_Track_leads_to_the_menu()
        {
            yield return SceneManager.LoadSceneAsync("RaceCircuit");
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Menu"));
        }

        [UnityTest]
        public IEnumerator Several_Players_put_a_name_together_at_the_same_time_and_race_with_it()
        {
            yield return Choose("Race", ("Laps", "1"), ("Bots", "Easy"));
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey, keyboard.enterKey);
            yield return Tap(gamepads[0].buttonNorth, keyboard.qKey, gamepads[0].buttonSouth, keyboard.sKey, keyboard.spaceKey);
            // Bo and Al, with one letter taken back.
            yield return Tap(gamepads[0].dpad.down, keyboard.sKey, gamepads[0].dpad.down, keyboard.dKey, gamepads[0].dpad.right);
            Assert.That(TestScene.AllShown("new-name-text"), Is.EqualTo(new[] { "B", "A" }));
            yield return Times(3, keyboard.sKey);
            yield return Tap(keyboard.dKey, keyboard.aKey);
            Assert.That(TestScene.AllShown("letter")[1], Is.EqualTo("c"));
            yield return Times(9, keyboard.sKey);
            yield return Times(15, gamepads[0].dpad.down);
            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey);
            Assert.That(TestScene.AllShown("player"), Is.EqualTo(new[] { "Bo", "Al", "Player 3", "Player 4" }));

            yield return Tap(gamepads[0].buttonSouth, keyboard.spaceKey, keyboard.enterKey);
            yield return StartRace(gamepads[0].buttonSouth);
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That(race.Standings.Where(vehicle => race.PlayerNumberOf(vehicle) != null).Select(race.NameOf).Where(name => name != ""), Is.EquivalentTo(new[] { "Bo", "Al" }));
            yield return FinishRace();
            Assert.That(TestScene.Results().Count(result => result.Contains(", Bo,") || result.Contains(", Al,") || result.Contains(", Player 3,")), Is.EqualTo(3));

            yield return WaitForQuestion();
            yield return SkipAwards();
            yield return Tap(gamepads[0].dpad.right, gamepads[0].buttonSouth);
            yield return null;
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth);
            Assert.That(TestScene.AllShown("player"), Is.EqualTo(new[] { "Bo", "Al", "Player 3", "Player 4" }), "still there");
        }

        [UnityTest]
        public IEnumerator While_somebody_types_a_name_the_keys_do_nothing_else()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.enterKey, keyboard.spaceKey, gamepads[0].buttonSouth);
            var before = Vehicles().Select(LookOf).ToArray();
            yield return Tap(keyboard.qKey, keyboard.spaceKey);
            yield return Type("  Jörg <Weiß> der Große");
            yield return Tap(keyboard.wKey, keyboard.dKey, keyboard.spaceKey, keyboard.upArrowKey, keyboard.rightArrowKey, keyboard.rightShiftKey, gamepads[0].dpad.right);
            Assert.That(TestScene.AllShown("new-name-text"), Is.EqualTo(new[] { "Jörg\u00A0Weiß\u00A0de_" }));
            Assert.That(Vehicles().Take(2).Select(LookOf), Is.EqualTo(before.Take(2)), "the other one at the keyboard waits");
            Assert.That(Vehicles()[2].Model, Is.Not.EqualTo(before[2].model), "but nobody with a gamepad");
            yield return Tap(keyboard.backspaceKey, keyboard.backspaceKey);
            Assert.That(Vehicles().Count, Is.EqualTo(3), "nobody has left");
            yield return Tap(keyboard.enterKey);
            Assert.That(TestScene.AllShown("player").Take(3), Is.EqualTo(new[] { "Player 1", "Jörg Weiß", "Player 3" }));
            Assert.That(TestScene.AllShown("ready"), Is.Empty, "the key that ends the name does nothing else");

            yield return Tap(keyboard.rightArrowKey);
            Assert.That(Vehicles()[0].Model, Is.Not.EqualTo(before[0].model), "it is a normal key again");
        }

        [UnityTest]
        public IEnumerator This_PC_remembers_names_with_their_Vehicle_and_Player_Marker_until_they_are_removed()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey);
            yield return TypeName("Anna");
            yield return Tap(keyboard.dKey, keyboard.sKey, keyboard.sKey, keyboard.spaceKey);
            var chosen = LookOf(Vehicles()[0]);
            yield return Tap(keyboard.escapeKey);
            yield return TypeName("Ben");
            yield return Tap(keyboard.aKey, keyboard.spaceKey);

            // As if the game was started again.
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonNorth);
            Assert.That(TestScene.AllShown("known-name"), Is.EqualTo(new[] { "New: letters", "No name", "Ben", "Anna" }), "the last used first");
            Assert.That(TestScene.Screen.Query("known-name").Where(entry => entry.ClassListContains("selected")).First().Q<Label>().text, Is.EqualTo("Ben"));
            yield return Tap(gamepads[0].dpad.down, gamepads[0].buttonSouth);
            Assert.That(TestScene.AllShown("player")[0], Is.EqualTo("Anna"));
            Assert.That(LookOf(Vehicles()[0]), Is.EqualTo(chosen));

            yield return Tap(gamepads[1].buttonSouth, gamepads[1].buttonNorth);
            Assert.That(TestScene.AllShown("known-name"), Has.None.EqualTo("Anna"), "she plays already");
            yield return Tap(gamepads[1].buttonNorth);
            Assert.That(TestScene.AllShown("naming-question"), Is.EqualTo(new[] { "Remove Ben?" }));
            yield return Tap(gamepads[1].buttonEast);
            Assert.That(TestScene.AllShown("known-name"), Does.Contain("Ben"));
            yield return Tap(gamepads[1].buttonNorth, gamepads[1].buttonSouth);
            Assert.That(TestScene.AllShown("known-name"), Has.None.EqualTo("Ben"));
            Assert.That(GameOptions.Load().Names, Is.EqualTo(new[] { "Anna" }));
        }

        [UnityTest]
        public IEnumerator Nobody_gets_the_name_or_the_Player_Marker_of_somebody_else_on_this_PC()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey);
            yield return TypeName("Anna");
            yield return Tap(keyboard.sKey, keyboard.spaceKey);
            var marker = LookOf(Vehicles()[0]).marker;
            yield return Times(4, keyboard.escapeKey);
            Assert.That((Step, Vehicles().Length), Is.EqualTo(("1 Mode", 0)), "the first one leaves on the first page");
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth);
            for (var i = 0; i < 8 && LookOf(Vehicles()[0]).marker != marker; i++) yield return Tap(gamepads[0].dpad.down);
            yield return Tap(keyboard.spaceKey, keyboard.qKey);
            // The only known one is selected already.
            yield return Tap(keyboard.spaceKey);
            Assert.That(TestScene.AllShown("player").Take(2), Is.EqualTo(new[] { "Player 1", "Anna" }));
            Assert.That(LookOf(Vehicles()[1]).marker, Is.Not.EqualTo(marker));
            yield return Tap(gamepads[0].dpad.down, keyboard.qKey, keyboard.spaceKey);
            Assert.That(LookOf(Vehicles()[1]).marker, Is.EqualTo(marker), "still remembered, now that it is free");

            yield return Tap(keyboard.enterKey, keyboard.rightShiftKey, keyboard.enterKey);
            yield return Type("anna");
            yield return Tap(keyboard.enterKey);
            Assert.That(TestScene.AllShown("naming-question"), Is.EqualTo(new[] { "Somebody here has this name already" }));
            yield return Type("b");
            Assert.That(TestScene.AllShown("naming-question"), Is.Empty);
            yield return Tap(keyboard.enterKey);
            Assert.That(TestScene.AllShown("player")[2], Is.EqualTo("annab"));
        }

        [UnityTest]
        public IEnumerator Nobody_removes_another_name_because_somebody_else_has_taken_the_one_in_question()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey);
            foreach (var name in new[] { "Cem", "Ben", "Anna" }) yield return TypeName(name);
            yield return Times(3, keyboard.escapeKey);
            yield return Choose("Race");
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            yield return Tap(gamepads[0].buttonNorth, gamepads[0].buttonNorth, gamepads[1].buttonNorth);
            Assert.That(TestScene.AllShown("naming-question"), Is.EqualTo(new[] { "Remove Anna?" }));
            yield return Tap(gamepads[1].buttonSouth);
            Assert.That(TestScene.AllShown("player")[1], Is.EqualTo("Anna"));
            Assert.That(TestScene.AllShown("naming-question"), Is.Empty);
            yield return Tap(gamepads[0].buttonEast);
            Assert.That(GameOptions.Load().Names, Is.EquivalentTo(new[] { "Anna", "Ben", "Cem" }));
        }

        [UnityTest]
        public IEnumerator Only_spaces_are_no_name_and_a_name_can_be_given_up()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey);
            yield return TypeName("Anna");
            yield return TypeName("   ", keyboard.wKey, keyboard.wKey, keyboard.wKey);
            Assert.That(TestScene.AllShown("player")[0], Is.EqualTo("Player 1"));
            Assert.That(GameOptions.Load().Names, Is.EqualTo(new[] { "Anna" }));
            yield return Tap(keyboard.qKey, keyboard.spaceKey);
            Assert.That(TestScene.AllShown("player")[0], Is.EqualTo("Anna"));
            yield return Tap(keyboard.qKey, keyboard.wKey, keyboard.spaceKey);
            Assert.That(TestScene.AllShown("player")[0], Is.EqualTo("Player 1"));
        }

        [UnityTest]
        public IEnumerator Choosing_a_name_fits_on_the_screen_and_is_large_enough_for_a_TV(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language)
        {
            Texts.Language = language;
            UseScreen(screenShape);
            yield return Choose(Texts.Get("contest.Race"));
            yield return Tap(keyboard.spaceKey);
            foreach (var name in new[] { "Anna", "Ben", "Cem", "Dörte" }) yield return TypeName(name);
            yield return TypeName("Maximilianos");
            yield return AssertReadable(screenShape);
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth, keyboard.enterKey);
            yield return Tap(gamepads[0].buttonNorth, gamepads[1].buttonNorth, keyboard.qKey, keyboard.rightShiftKey);
            yield return AssertReadable(screenShape);
            yield return Tap(gamepads[1].buttonNorth, gamepads[0].dpad.up, gamepads[0].dpad.up, gamepads[0].buttonSouth, keyboard.wKey, keyboard.wKey, keyboard.wKey, keyboard.spaceKey);
            yield return Type("Maximilianos");
            yield return Times(11, gamepads[0].dpad.down, gamepads[0].dpad.right);
            yield return AssertReadable(screenShape);
            yield return Times(12, keyboard.backspaceKey);
            yield return Type("WWWWWWWWWWWW");
            yield return null;
            var typed = TestScene.Screen.Query<Label>("new-name-text").Where(TestScene.IsShown).ToList().Single(text => text.text.StartsWith("W"));
            Assert.That(typed.worldBound.width, Is.LessThanOrEqualTo(typed.parent.worldBound.width));
        }

        [UnityTest]
        public IEnumerator Everything_fits_on_the_screen_and_is_large_enough_for_a_TV(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language)
        {
            Texts.Language = language;
            UseScreen(screenShape);
            yield return AssertReadable(screenShape);
            AssertLabelsStayOnTheirPlates("tile");
            yield return Tap(keyboard.spaceKey);
            yield return AssertReadable(screenShape);
            yield return Tap(keyboard.spaceKey);
            yield return AssertReadable(screenShape);
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth, keyboard.spaceKey);
            yield return AssertReadable(screenShape);
            yield return Tap(keyboard.spaceKey);
            yield return AssertReadable(screenShape);
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            yield return AssertReadable(screenShape);

            // The most that there can be on the last page.
            yield return Times(3, gamepads[0].buttonEast);
            yield return Choose("Autoball", (Texts.Get("menu.bots"), Texts.Get("bots.none")));
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth, keyboard.spaceKey, keyboard.enterKey, keyboard.enterKey);
            for (var player = 1; player < 4; player += 2) yield return SetUp(Texts.Get("menu.team", Texts.Get("player", player + 1)), Texts.Get("team.Stripes"));
            Assert.That(TestScene.Shown("notice"), Is.Not.Empty);
            yield return AssertReadable(screenShape);
            Assert.That(Selected, Is.Not.EqualTo(Texts.Get("menu.let-bots-in")));
        }

        [UnityTest]
        public IEnumerator Every_text_about_a_network_game_can_be_read_from_the_sofa(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language)
        {
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            yield return SelectTile(Texts.Get("menu.lan"));
            yield return AssertReadable(screenShape);
            yield return Tap(keyboard.spaceKey);
            game.End = NetworkGameEnd.ConnectionLost;
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            yield return AssertReadable(screenShape);
            yield return Tap(gamepads[1].buttonEast, gamepads[1].buttonEast);
            game.Games = Enumerable.Range(1, 5).Select(i => new OpenGame($"LIVING-ROOM-PC-{i}", "", 7979, 9 - i, true)).ToArray();
            game.End = NetworkGameEnd.DifferentVersion;
            yield return AssertReadable(screenShape);
            game.Others = Everybody(7);
            for (var i = 0; i < 6; i++) game.Others[i].Name = "Maximilianos";
            game.SetByHost = new GameOptions { Track = "RaceCircuit" };
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(TestScene.AllShown("lobby-player-name"), Is.EqualTo(Enumerable.Repeat("Maximilianos", 6).Concat(new[] { Texts.Get("player", 7), Texts.Get("player", 8) })));
            yield return AssertReadable(screenShape);
            (game.IsHere, game.IsRaceOn) = (false, true);
            yield return AssertReadable(screenShape);
        }

        [UnityTest]
        public IEnumerator Every_text_about_a_game_on_the_Server_can_be_read_from_the_sofa(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language)
        {
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            yield return LookOnServer(gamepads[0]);
            yield return AssertReadable(screenShape);
            foreach (var problem in new[] { NetworkGameEnd.ServerNotFound, NetworkGameEnd.DifferentVersion })
            {
                game.Problem = problem;
                yield return AssertReadable(screenShape);
            }
            game.Problem = null;
            game.OnServer = Enumerable.Range(1, 8).Select(i => new OpenGame($"WWWWWWWWWWWWWWWW {i}", "server", 7979, 9 - i, true, $"{i}", true)).ToArray();
            foreach (var end in new[] { NetworkGameEnd.WrongJoinCode, NetworkGameEnd.ServerFull, NetworkGameEnd.TooManyGames })
            {
                game.End = end;
                yield return AssertReadable(screenShape);
            }
            for (var i = 0; i < 3 && !Selected.StartsWith("WWW"); i++) yield return Tap(gamepads[0].dpad.up);
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(TestScene.AllShown("caption").Length, Is.EqualTo(2), "asks for the Join Code");
            yield return AssertReadable(screenShape);
            yield return Tap(gamepads[0].buttonEast, gamepads[0].dpad.down);
            yield return AssertReadable(screenShape);
            for (var i = 0; i < 3 && Selected != Texts.Get("menu.create-game"); i++) yield return Tap(gamepads[0].dpad.down);
            yield return Tap(gamepads[0].buttonSouth);
            yield return AssertReadable(screenShape);

            game.Others = Everybody(6);
            for (var i = 0; i < 6; i++) game.Others[i].Name = "Maximilianos";
            yield return Tap(gamepads[1].buttonSouth, gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            game.Create("WWWWWWWWWWWWWWWWWW", "WWWWWWWW", new GameOptions { Track = "RaceCircuit" });
            yield return AssertReadable(screenShape);
            game.IsHere = false;
            yield return AssertReadable(screenShape);
        }

        [UnityTest]
        public IEnumerator Whoever_creates_a_game_on_the_Server_can_name_and_protect_it([Values] bool isTyped)
        {
            var game = PretendedGame.Begin();
            game.OnServer = new OpenGame[0];
            yield return isTyped ? LookOnServer(keyboard.spaceKey) : LookOnServer(gamepads[0]);
            Assert.That(TestScene.Shown("notice"), Does.StartWith("No games yet"));
            var (up, down, confirm) = isTyped ? (keyboard.wKey, keyboard.sKey, (ButtonControl)keyboard.spaceKey) : (gamepads[0].dpad.up, gamepads[0].dpad.down, gamepads[0].buttonSouth);
            yield return Tap(confirm);
            Assert.That(Selected, Is.EqualTo("Create the game"), "one more press is enough");
            var suggested = ValueOf("Name of the game");
            Assert.That(suggested, Is.Not.Empty);
            Assert.That(ValueOf("Join Code"), Does.StartWith("None"));

            yield return Tap(up, confirm);
            if (isTyped)
            {
                yield return Type("cow");
                yield return Tap(keyboard.enterKey);
                Assert.That(TestScene.Shown("notice"), Is.EqualTo("A Join Code has 4 to 8 letters and digits"));
                yield return Type("7 !s");
                Assert.That(ValueOf("Join Code"), Is.EqualTo("COW7S_"));
                yield return Tap(keyboard.enterKey, up, confirm);
                yield return Times(suggested.Length, keyboard.backspaceKey);
                yield return Type("Barn");
                yield return Tap(keyboard.enterKey);
            }
            else
            {
                yield return Times(3, gamepads[0].dpad.down, gamepads[0].dpad.right);
                Assert.That(ValueOf("Join Code"), Is.EqualTo("BBB[A]"));
                yield return Tap(gamepads[0].dpad.up, gamepads[0].buttonSouth);
                yield return Tap(confirm, gamepads[0].buttonEast);
                Assert.That(ValueOf("Join Code"), Does.StartWith("None"), "it can also be taken away again");
                yield return Tap(confirm);
                yield return Times(3, gamepads[0].dpad.down, gamepads[0].dpad.right);
                yield return Tap(gamepads[0].dpad.up, gamepads[0].buttonSouth);
                yield return Tap(up, confirm);
                yield return Times(suggested.Length + 1, gamepads[0].dpad.left);
                yield return Tap(gamepads[0].dpad.down, gamepads[0].dpad.down, gamepads[0].buttonSouth);
            }
            var expected = isTyped ? ("Barn", "COW7S") : ("B", "BBB9");
            Assert.That((ValueOf("Name of the game"), ValueOf("Join Code")), Is.EqualTo(expected));
            yield return Tap(down, down, confirm);
            Assert.That(game.Created, Is.EqualTo(expected));
            Assert.That(TestScene.Shown("game-title"), Is.EqualTo($"{expected.Item1}\nJoin Code: {expected.Item2}"), "for those who still want to come");
            Assert.That(TestScene.AllShown("caption"), Has.None.EqualTo("Close the LAN game"));
            Assert.That(game.Players.Count, Is.EqualTo(1), "nobody has joined by typing");
            Assert.That(Selected, Is.EqualTo("Start the Race"));
        }

        [UnityTest]
        public IEnumerator A_protected_game_asks_for_its_Join_Code_but_not_twice()
        {
            var game = PretendedGame.Begin();
            game.OnServer = new[] { new OpenGame("Kitchen", "server", 7979, 2, false, "k1", true), new OpenGame("Attic", "server", 7980, 2, true, "a1") };
            yield return LookOnServer(gamepads[0]);
            Assert.That((ValueOf("Kitchen"), ValueOf("Attic")), Is.EqualTo(("2/8, Join Code", "2/8, underway")));
            yield return Tap(gamepads[0].dpad.up, gamepads[0].dpad.up, gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("Kitchen asks for a Join Code"));
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("A Join Code has 4 to 8 letters and digits"));
            yield return Tap(gamepads[0].dpad.right, gamepads[0].dpad.right);
            game.SetByHost = new GameOptions { Track = "RaceCircuit" };
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(game.GivenCode, Is.EqualTo("AAAA"));
            Assert.That(NetworkPlay.Together, Is.Not.Null);

            game.Leave();
            game.End = NetworkGameEnd.WrongJoinCode;
            yield return null;
            GameOptions.RememberJoinCode("k1", "AAAA");
            Assert.That((Step, TestScene.Shown("notice")), Is.EqualTo(("3 Games", "That was the wrong Join Code. Try again!")));
            yield return Tap(gamepads[0].dpad.up, gamepads[0].dpad.up, gamepads[0].buttonSouth);
            Assert.That(NetworkPlay.Together, Is.Not.Null, "it is remembered");
        }

        [UnityTest]
        public IEnumerator Without_the_Server_the_menu_says_so_and_goes_back_to_the_LAN()
        {
            var game = PretendedGame.Begin();
            game.Problem = NetworkGameEnd.ServerNotFound;
            yield return LookOnServer(gamepads[0]);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("The Server does not answer. Games on the LAN still work"));
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "Back" }));
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That((Step, Joined), Is.EqualTo(("2 Players", 1)));
            yield return Tap(gamepads[0].buttonEast);
            Assert.That(TestScene.AllShown("caption"), Has.Member("LAN game"));
        }

        [UnityTest]
        public IEnumerator The_Leader_sets_up_another_contest_from_the_Lobby_and_everybody_sees_it([Values(0, 1, 2)] int device, [Values] bool isOnServer)
        {
            var game = PretendedGame.Begin();
            var (_, _, _, right, confirm, back) = ButtonsOf(device);
            game.Others = Everybody(2);
            game.SetByHost = new GameOptions { Track = "RaceCircuit", Laps = 7 };
            (game.IsIn, game.IsHere, game.IsServed) = (true, true, isOnServer);
            yield return null;
            yield return Tap(confirm, confirm);
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "View", "Start the Race", "Change the mode", "Change the options", "Preferences", "Help", isOnServer ? "Leave the game" : "Close the LAN game" }));
            Assert.That(Selected, Is.EqualTo("Start the Race"));
            Assert.That(TestScene.Shown("summary-contest"), Is.EqualTo("Race"));
            Assert.That(TestScene.Shown("summary-options"), Does.Contain("Laps: 7"));

            yield return SelectWith(device, "Change the mode");
            yield return Push(confirm);
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "Race", "Derby", "Autoball", "Knockout" }), "only the ways to play together");
            Assert.That((Step, Selected), Is.EqualTo(("4 Lobby", "Race")));
            yield return Tap(right, back);
            Assert.That((Selected, game.SetByHost.Contest), Is.EqualTo(("Start the Race", ContestKind.Race)), "back in the Lobby, and nothing has changed");

            yield return SelectWith(device, "Change the mode");
            yield return Tap(confirm, right, right, right, confirm);
            Assert.That(game.SetByHost.Contest, Is.EqualTo(ContestKind.Knockout), "at once");
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "Track", "Weather", "Bots", "Back to the Lobby" }));
            yield return SelectWith(device, "Weather");
            yield return Push(right);
            Assert.That(game.SetByHost.Weather, Is.EqualTo(WeatherChoice.Rain));
            game.Others = Everybody(5);
            yield return null;
            Assert.That(Selected, Is.EqualTo("Weather"), "others can join meanwhile");
            Assert.That(game.Players.All(player => player.IsReady), Is.True, "and nobody has to wait");
            yield return Push(back);
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "Race", "Derby", "Autoball", "Knockout" }), "one step");
            Assert.That(Selected, Is.EqualTo("Knockout"));
            yield return Push(confirm);
            Assert.That(Selected, Is.EqualTo("Back to the Lobby"));
            yield return Push(confirm);
            Assert.That((Step, Selected), Is.EqualTo(("4 Lobby", "Start the Knockout")));
            Assert.That(TestScene.Shown("summary-options"), Does.Contain("Rain"));
            Assert.That(TestScene.AllShown("lobby-player-name").Length, Is.EqualTo(6));

            yield return SelectWith(device, "Change the options");
            yield return Tap(confirm, back);
            Assert.That(Selected, Is.EqualTo("Start the Knockout"), "back to where they came from");
            var last = GameOptions.Load();
            Assert.That((last.Contest, last.Weather), Is.EqualTo((ContestKind.Knockout, WeatherChoice.Rain)), "for the next game that this PC opens");
            Assert.That(game.IsIn, Is.True);
            yield return Push(confirm);
            Assert.That(game.StartedRaces, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator A_Leader_who_loses_the_game_while_they_choose_is_told_so([Values("Change the mode", "Change the options")] string page)
        {
            var game = PretendedGame.Begin();
            game.OnServer = new OpenGame[0];
            yield return LookOnServer(keyboard.spaceKey);
            game.Create("Kitchen", "", new GameOptions { Track = "RaceCircuit" });
            yield return null;
            yield return Select(page);
            yield return Tap(keyboard.spaceKey);
            game.Leave();
            game.End = NetworkGameEnd.ServerLost;
            yield return null;
            Assert.That(Step, Is.EqualTo("3 Games"));
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("The connection to the game is gone"));
        }

        [UnityTest]
        public IEnumerator Bots_can_be_let_in_right_in_the_Lobby()
        {
            var game = PretendedGame.Begin();
            game.SetByHost = new GameOptions { Contest = ContestKind.Knockout, Track = "RaceCircuit", Bots = null };
            game.IsIn = game.IsHere = true;
            yield return null;
            yield return JoinAlone();
            Assert.That(Selected, Is.EqualTo("Let Bots in"));
            yield return Tap(keyboard.spaceKey);
            Assert.That(game.SetByHost.Bots, Is.Not.Null);
            Assert.That((TestScene.Shown("notice"), Selected), Is.EqualTo(("", "Start the Knockout")));

            game.SetByHost.Bots = null;
            game.IsHere = false;
            yield return null;
            Assert.That(TestScene.AllShown("caption"), Has.None.EqualTo("Let Bots in"), "only the Leader decides that");
        }

        [UnityTest]
        public IEnumerator A_full_Lobby_with_Teams_can_be_read_from_the_sofa(
            [Values(16f / 9f, 4f / 3f, 5f / 4f, 21f / 9f)] float screenShape, [Values("English", "German")] string language, [Values] bool isLeader)
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            var game = PretendedGame.Begin();
            Texts.Language = language;
            UseScreen(screenShape);
            game.Others = Everybody(6);
            for (var i = 0; i < 6; i++) (game.Others[i].Name, game.Others[i].Team) = ("Maximilianos", (Team)(i % 2));
            game.Create("WWWWWWWWWWWWWWWWWW", "WWWWWWWW", new GameOptions { Contest = ContestKind.Autoball, Track = "RaceCircuit", Weather = WeatherChoice.Random });
            game.IsHere = isLeader;
            yield return null;
            yield return Tap(keyboard.spaceKey, keyboard.enterKey, keyboard.spaceKey, keyboard.enterKey);
            Assert.That(TestScene.AllShown("lobby-player-name").Length, Is.EqualTo(8));
            Assert.That(TestScene.AllShown("caption"), Has.Member(Texts.Get("menu.halves")));
            yield return AssertReadable(screenShape);
            if (!isLeader) yield break;
            foreach (var page in new[] { "menu.change-mode", "menu.change-options" })
            {
                yield return Select(Texts.Get(page));
                yield return Tap(keyboard.spaceKey);
                yield return AssertReadable(screenShape);
                yield return Tap(keyboard.escapeKey);
            }
        }

        [UnityTest]
        public IEnumerator Whoever_takes_the_lead_can_change_the_Race_and_start_it()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(2);
            game.Others[0].Name = "Anna";
            game.SetByHost = new GameOptions { Track = "RaceCircuit", Laps = 7 };
            (game.IsIn, game.IsServed) = (true, true);
            yield return null;
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("Anna starts the game"));
            Assert.That(Selected, Is.EqualTo("Leave the game"));

            game.IsHere = true;
            yield return null;
            Assert.That(TestScene.Shown("summary-options"), Does.Contain("Laps: 7"), "nothing changes by itself");
            yield return Select("Change the options");
            yield return Tap(keyboard.spaceKey);
            yield return SetUp("Laps", "8");
            Assert.That(game.SetByHost.Laps, Is.EqualTo(8));
            yield return Tap(keyboard.escapeKey);
            yield return Select("Start the Race");
            yield return Tap(keyboard.spaceKey);
            Assert.That(game.StartedRaces, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator A_guest_sees_what_the_Host_has_set_and_can_only_change_what_is_up_to_each_PC_and_leave()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(2);
            game.SetByHost = new GameOptions { Track = "RaceCircuit", Laps = 7, Bots = null };
            game.IsIn = true;
            yield return null;
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("summary-contest"), Is.EqualTo("Race"));
            Assert.That(TestScene.Shown("summary-options"), Is.EqualTo("Race circuit  ·  Sun  ·  Laps: 7  ·  Bots: None  ·  Refuelling: On"));
            Assert.That(TestScene.AllShown("caption"), Is.EqualTo(new[] { "View", "Preferences", "Help", "Leave the LAN game" }));
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("The Host starts the game"));
            Assert.That(Selected, Is.EqualTo("Leave the LAN game"));
            yield return Tap(gamepads[0].dpad.up, gamepads[0].dpad.up);
            Assert.That(Selected, Is.EqualTo("Preferences"));
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].dpad.left);
            foreach (var _ in new[] { "Sounds", "Resolution", "Graphics quality", "Screen shake", "Rumble", "Highlights" }) yield return Tap(gamepads[0].dpad.down, gamepads[0].dpad.right);
            Assert.That(new[] { "Music", "Sounds", "Resolution", "Graphics quality", "Screen shake", "Rumble", "Highlights" }.Select(ValueOf), Is.EqualTo(new[] { "< 7 >", "< Off >", "< 1280 × 720 >", "< Medium >", "< Off >", "< Off >", "< Off >" }));
            Assert.That(NetworkPlay.Together, Is.Not.Null, "it goes on meanwhile");
            Assert.That(game.Players.All(player => player.IsReady), Is.True, "nobody has to wait for them");
            yield return Tap(gamepads[0].buttonEast);
            Assert.That(Selected, Is.EqualTo("Preferences"));
            yield return Tap(gamepads[0].dpad.down, gamepads[0].dpad.down);
            Assert.That(Selected, Is.EqualTo("Leave the LAN game"));
            (game.SetByHost.Contest, game.SetByHost.Arena) = (ContestKind.Derby, "Scrapyard");
            yield return null;
            Assert.That((TestScene.Shown("summary-contest"), TestScene.Shown("summary-options")), Is.EqualTo(("Derby", "Scrapyard  ·  Sun  ·  Bots: None")), "sees every change");
            game.IsRaceOn = true;
            yield return null;
            Assert.That(TestScene.Shown("notice"), Does.StartWith("The others are still driving"));
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(NetworkPlay.Together, Is.Null);
            Assert.That(Selected, Is.EqualTo("Start the Race"));
        }

        [UnityTest]
        public IEnumerator Music_and_sounds_have_volumes_of_their_own_that_this_PC_remembers()
        {
            var music = Object.FindAnyObjectByType<Music>().GetComponent<AudioSource>();
            var before = music.volume;
            yield return OpenPreferences();
            yield return SetUp("Sounds", "3");
            Assert.That(Volumes.Sounds, Is.InRange(0.01f, 0.5f));
            Assert.That(music.volume, Is.EqualTo(before));
            Assert.That(music.ignoreListenerVolume, Is.True);

            yield return SetUp("Music", "Off");
            Assert.That(music.volume, Is.Zero);
            Assert.That(Volumes.Sounds, Is.GreaterThan(0f));

            yield return SceneManager.LoadSceneAsync("RaceCircuit");
            yield return null;
            Assert.That(Object.FindAnyObjectByType<Music>().GetComponent<AudioSource>().volume, Is.Zero);
            Assert.That(Volumes.Sounds, Is.InRange(0.01f, 0.5f));
        }

        [UnityTest]
        public IEnumerator The_resolution_is_one_that_fits_the_screen_and_takes_effect_at_once()
        {
            var monitor = new PretendedMonitor();
            GameResolution.Monitor = monitor;
            yield return OpenPreferences();
            yield return SetUp("Resolution", "1920 × 1080 (screen)");
            foreach (var (shown, drawn) in new[] { ("1280 × 720", new ScreenSize(1280, 720)), ("1366 × 768", new ScreenSize(1365, 768)), ("1920 × 1080 (screen)", monitor.Own), ("1280 × 720", new ScreenSize(1280, 720)) })
            {
                yield return Tap(keyboard.dKey);
                Assert.That(ValueOf("Resolution"), Is.EqualTo($"< {shown} >"));
                Assert.That(monitor.Shown, Is.EqualTo(drawn));
            }

            Assert.That(GameResolution.Of(GameOptions.Load()), Is.EqualTo(new ScreenSize(1280, 720)), "remembered");
            monitor.Own = new ScreenSize(1920, 1200);
            yield return null;
            yield return null;
            Assert.That(monitor.Shown, Is.EqualTo(monitor.Own), "on another screen");
            Assert.That(ValueOf("Resolution"), Is.EqualTo("< 1920 × 1200 (screen) >"));
        }

        [UnityTest]
        public IEnumerator The_Graphics_Quality_takes_effect_at_once_and_is_remembered()
        {
            var usual = GraphicsSettings.currentRenderPipeline;
            yield return OpenPreferences();
            Assert.That(ValueOf("Graphics quality"), Is.EqualTo("< High >"), "as long as nobody has chosen another one");
            foreach (var (level, quality) in new[] { ("Medium", GraphicsQuality.Medium), ("Low", GraphicsQuality.Low) })
            {
                yield return SetUp("Graphics quality", level);
                Assert.That(GraphicsSettings.currentRenderPipeline, Is.Not.EqualTo(usual));
                Assert.That(GameOptions.Load().GraphicsQuality, Is.EqualTo(quality));
            }
            yield return SetUp("Graphics quality", "High");
            Assert.That(GraphicsSettings.currentRenderPipeline, Is.EqualTo(usual));
        }

        [UnityTest]
        public IEnumerator A_network_game_leads_over_the_Players_to_the_list_of_games_and_back([Values("LAN game", "Internet game")] string tile)
        {
            var game = PretendedGame.Begin();
            game.OnServer = new OpenGame[0];
            yield return SelectTile(tile);
            yield return Tap(keyboard.spaceKey);
            Assert.That((Step, TestScene.AllShown("step")[0]), Is.EqualTo(("2 Players", $"1 {tile}")));
            yield return Tap(keyboard.escapeKey);
            Assert.That((Step, Selected), Is.EqualTo(("1 Mode", tile)));
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey, keyboard.dKey, keyboard.spaceKey);
            var chosen = LookOf(Vehicles()[0]);
            Assert.That((Step, Selected), Is.EqualTo(("3 Games", tile == "LAN game" ? "Open a new game" : "Create a new game")));
            yield return Tap(keyboard.escapeKey);
            Assert.That((Step, Joined, LookOf(Vehicles()[0])), Is.EqualTo(("2 Players", 1, chosen)));
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey);
            if (tile != "LAN game") yield return Tap(keyboard.spaceKey);
            Assert.That(Step, Is.EqualTo("4 Lobby"));
            Assert.That(game.IsIn, Is.True);

            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            Assert.That(Selected, Is.EqualTo(tile), "remembered");
        }

        [UnityTest]
        public IEnumerator That_a_game_was_too_full_is_forgotten_once_somebody_has_left()
        {
            var game = PretendedGame.Begin();
            game.Games = new[] { new OpenGame("Kitchen", "", 7979, 7, false) };
            yield return SelectTile("LAN game");
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey, gamepads[0].buttonSouth, keyboard.spaceKey, gamepads[0].buttonSouth);
            yield return Select("Kitchen");
            yield return Tap(keyboard.spaceKey);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("This game has no room for 2 Players"));
            yield return Tap(keyboard.escapeKey, gamepads[0].buttonEast, keyboard.spaceKey);
            Assert.That(Step, Is.EqualTo("3 Games"));
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("These games are open on the LAN"));
        }

        [UnityTest]
        public IEnumerator Those_who_stay_still_see_the_page_of_the_Players_after_the_first_one_has_left()
        {
            yield return Choose("Race");
            yield return Tap(keyboard.spaceKey, gamepads[0].buttonSouth, gamepads[0].buttonSouth);
            yield return Tap(keyboard.escapeKey, keyboard.escapeKey, keyboard.escapeKey);
            Assert.That(Step, Is.EqualTo("1 Mode"));
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth);
            Assert.That((Step, Joined), Is.EqualTo(("3 Players", 1)));
        }

        [UnityTest]
        public IEnumerator Whoever_takes_over_the_lead_keeps_their_own_last_contest_until_they_choose_another_one()
        {
            var own = new GameOptions { Contest = ContestKind.Derby, Track = "RaceCircuit", Arena = "Scrapyard" };
            own.Save();
            yield return SceneManager.LoadSceneAsync("Menu");
            var game = PretendedGame.Begin();
            game.Others = Everybody(2);
            game.SetByHost = new GameOptions { Contest = ContestKind.Knockout, Track = "RaceCircuit", Arena = "Scrapyard" };
            (game.IsIn, game.IsHere, game.IsServed) = (true, true, true);
            yield return null;
            yield return Tap(keyboard.spaceKey, keyboard.spaceKey);
            yield return Select("Preferences");
            yield return Tap(keyboard.spaceKey, keyboard.dKey, keyboard.escapeKey);
            Assert.That(GameOptions.Load().Contest, Is.EqualTo(ContestKind.Derby));
            yield return Select("Change the options");
            yield return Tap(keyboard.spaceKey);
            yield return SetUp("Weather", "Rain");
            Assert.That(GameOptions.Load().Contest, Is.EqualTo(ContestKind.Knockout));
        }

        [UnityTest]
        public IEnumerator Whoever_comes_back_because_the_Host_has_left_is_told_so_while_they_choose()
        {
            var game = PretendedGame.Begin();
            yield return SelectTile("LAN game");
            yield return Tap(keyboard.spaceKey);
            game.End = NetworkGameEnd.HostLeft;
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("end"), Is.EqualTo("The Host has ended the game"));
        }

        [UnityTest]
        public IEnumerator The_Host_only_starts_once_everybody_on_all_PCs_is_ready()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(3);
            game.Others[1].IsReady = false;
            game.Open(null, new GameOptions { Track = "RaceCircuit" });
            yield return null;
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth, gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("Not everybody is ready yet"));
            Assert.That(game.StartedRaces, Is.EqualTo(0));
            game.Others[1].IsReady = true;
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(game.StartedRaces, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Player_Markers_on_other_PCs_are_left_out_and_so_is_whoever_finds_no_room()
        {
            var game = PretendedGame.Begin();
            game.Others = Everybody(6);
            game.SetByHost = new GameOptions { Track = "RaceCircuit" };
            game.IsIn = true;
            yield return null;
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth, gamepads[2].buttonSouth);
            Assert.That(Joined, Is.EqualTo(2), "eight in all");
            Assert.That(TestScene.AllShown("join"), Is.EqualTo(new[] { "The game is full", "The game is full" }));
            Assert.That(game.Players.Select(player => player.Marker), Is.EquivalentTo(Enumerable.Range(0, 8)));
            var before = game.Players[6].Marker;
            yield return Tap(gamepads[0].dpad.down);
            Assert.That(game.Players[6].Marker, Is.EqualTo(before), "no other one is free");
        }

        [UnityTest]
        public IEnumerator The_same_LAN_game_stays_selected_when_another_one_is_gone()
        {
            var game = PretendedGame.Begin();
            game.Games = new[] { new OpenGame("Attic", "10.0.0.1", 7979, 1, false), new OpenGame("Kitchen", "10.0.0.2", 7979, 1, false) };
            yield return SelectTile("LAN game");
            yield return Tap(keyboard.spaceKey, gamepads[0].buttonSouth, gamepads[0].buttonSouth, gamepads[0].dpad.up);
            Assert.That(Selected, Is.EqualTo("Kitchen"));
            game.Games = game.Games.Skip(1).ToArray();
            yield return null;
            Assert.That(Selected, Is.EqualTo("Kitchen"));
            game.Games = new OpenGame[0];
            yield return null;
            Assert.That(Selected, Is.EqualTo("Open a new game"));
        }

        IEnumerator LookOnServer(Gamepad gamepad) => LookOnServer(gamepad.buttonSouth);

        IEnumerator LookOnServer(ButtonControl confirm)
        {
            yield return SelectTile(Texts.Get("menu.online"));
            yield return Tap(confirm, confirm, confirm);
        }

        /// <summary>Enters a name at the left half of the keyboard.</summary>
        /// <param name="wayThere">What selects typing in the list. Up from wherever it begins if nothing is given.</param>
        IEnumerator TypeName(string name, params ButtonControl[] wayThere)
        {
            yield return Tap(keyboard.qKey);
            if (wayThere.Length > 0) yield return Tap(wayThere);
            else
                while (!TestScene.Screen.Query("known-name").Where(TestScene.IsShown).ToList()[0].ClassListContains("selected") || TestScene.AllShown("known-name")[0] != Texts.Get("menu.type-name"))
                    yield return Tap(keyboard.wKey);
            yield return Tap(keyboard.spaceKey);
            yield return Type(name);
            yield return Tap(keyboard.enterKey);
        }

        IEnumerator Type(string text)
        {
            foreach (var letter in text) InputSystem.QueueTextEvent(keyboard, letter);
            yield return null;
            yield return null;
        }

        IEnumerator Times(int count, params ButtonControl[] buttons)
        {
            for (var i = 0; i < count; i++) yield return Tap(buttons);
        }

        /// <summary>They are ready, two on each PC.</summary>
        static LobbyPlayer[] Everybody(int count) =>
            Enumerable.Range(0, count).Select(i => new LobbyPlayer { PC = i / 2 + 1, Marker = i, IsReady = true }).ToArray();

        IEnumerator AssertReadable(float screenShape)
        {
            for (var i = 0; i < 3; i++) yield return null;
            var labels = TestScene.Screen.Query<Label>().Where(TestScene.IsShown).ToList();
            Assert.That(labels.Count, Is.GreaterThan(3));
            foreach (var label in labels)
            {
                var place = label.worldBound;
                Assert.That(label.resolvedStyle.fontSize, Is.GreaterThanOrEqualTo(28f), label.text);
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(0f), label.text);
                Assert.That(place.xMax, Is.LessThanOrEqualTo(Lines * screenShape), label.text);
                Assert.That(place.yMax, Is.LessThanOrEqualTo(Lines), label.text);
                Assert.That(labels.Any(other => other != label && other.worldBound.Overlaps(place)), Is.False, $"{label.text} is covered");
            }
        }

        static void AssertLabelsStayOnTheirPlates(string kindOfPlate)
        {
            foreach (var plate in TestScene.Screen.Query(kindOfPlate).ToList())
                foreach (var label in plate.Query<Label>().ToList())
                {
                    var (inside, outside) = (label.worldBound, plate.worldBound);
                    Assert.That(inside.xMax <= outside.xMax + 0.5f && inside.yMin >= outside.yMin - 0.5f && inside.yMax <= outside.yMax + 0.5f, $"{label.text} stays on its plate");
                }
        }

        /// <summary>Lays out the menu as on a screen of this shape.</summary>
        void UseScreen(float shape)
        {
            Camera.main.aspect = shape;
            screen = new RenderTexture(Mathf.RoundToInt(Lines * shape), Lines, 0);
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var document = menu.GetComponent<UIDocument>();
            settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = screen;
            document.panelSettings = settings;
        }

        /// <summary>From the tiles over the options of a contest to the choice of the Players.</summary>
        /// <param name="contest">Its name in the language of the menu.</param>
        IEnumerator Choose(string contest, params (string option, string value)[] options)
        {
            yield return SelectTile(contest);
            yield return Tap(keyboard.spaceKey);
            foreach (var (option, value) in options) yield return SetUp(option, value);
            yield return Select(Texts.Get("menu.go-on"));
            yield return Tap(keyboard.spaceKey);
        }

        IEnumerator SelectTile(string tile)
        {
            for (var line = 0; line < 2 && Selected != tile; line++)
            {
                for (var i = 0; i < 5 && Selected != tile; i++) yield return Tap(keyboard.dKey);
                if (Selected != tile) yield return Tap(keyboard.sKey);
            }
            for (var i = 0; i < 5 && Selected != tile; i++) yield return Tap(keyboard.dKey);
            Assert.That(Selected, Is.EqualTo(tile));
        }

        IEnumerator JoinAlone()
        {
            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
        }

        IEnumerator Select(string row) => SelectWith(1, row);

        /// <param name="device">See <see cref="ButtonsOf"/>.</param>
        IEnumerator SelectWith(int device, string row)
        {
            for (var i = 0; i < 20 && Selected != row; i++) yield return Push(ButtonsOf(device).down);
            Assert.That(Selected, Is.EqualTo(row));
        }

        /// <summary>Selects an option and changes it until it has this value.</summary>
        IEnumerator SetUp(string option, string value)
        {
            yield return Select(option);
            var row = TestScene.Screen.Query("row").ToList().First(shown => shown.ClassListContains("selected"));
            for (var i = 0; i < 10 && row.Q<Label>("value").text != $"< {value} >"; i++) yield return Tap(keyboard.dKey);
            Assert.That(row.Q<Label>("value").text, Is.EqualTo($"< {value} >"));
        }

        IEnumerator StartRace(ButtonControl confirm)
        {
            yield return Select(System.Enum.GetNames(typeof(ContestKind)).Select(kind => Texts.Get($"contest.{kind}.start")).Intersect(TestScene.AllShown("caption")).Single());
            yield return Tap(confirm);
            yield return null;
            Assert.That(Object.FindAnyObjectByType<Contest>(), Is.Not.Null);
        }

        /// <summary>Carries one Player over the line. The others don't get there in time.</summary>
        IEnumerator FinishRace(int winner = 0)
        {
            Physics.simulationMode = SimulationMode.Script;
            var race = Object.FindAnyObjectByType<Race>();
            var line = race.Track.CentreLine;
            TestScene.WaitForGreen(race);
            for (var i = -1; i <= line.Count + 1; i++)
            {
                Players[winner].GetComponent<Rigidbody>().position = line[(i + line.Count) % line.Count] + Vector3.up * 0.75f;
                race.Step(0.0001f);
            }
            race.Step(TestScene.DeltaTime);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return null;
            yield return null;
        }

        static IEnumerator WaitForQuestion()
        {
            Object.FindAnyObjectByType<Contest>().Step(4f);
            yield return null;
            yield return null;
        }

        /// <summary>Waits for them first.</summary>
        /// <param name="button">That of the first gamepad if there is none.</param>
        IEnumerator SkipAwards(ButtonControl button = null)
        {
            Object.FindAnyObjectByType<Contest>().Step(6f);
            yield return null;
            yield return null;
            Assert.That(TestScene.AllShown("award-name").Length, Is.EqualTo(Players.Count()));
            Object.FindAnyObjectByType<Contest>().Step(1f);
            yield return null;
            yield return Tap(button ?? gamepads[0].buttonSouth);
        }

        IEnumerator AssertDrivesAlone(int player, ButtonControl throttle)
        {
            var before = Players.Select(vehicle => vehicle.ForwardSpeed).ToArray();
            devices.Set(throttle, 1f);
            yield return new WaitForSeconds(0.35f);
            devices.Set(throttle, 0f);

            for (var i = 0; i < before.Length; i++)
                Assert.That(Players[i].ForwardSpeed - before[i], i == player ? Is.GreaterThan(1f) : Is.LessThan(0.2f), $"Player {i} gets faster while {player} accelerates");

            // Somebody who still rolls could push the next one.
            var giveUp = Time.time + 5f;
            yield return new WaitUntil(() => Time.time > giveUp || Players.All(vehicle => Mathf.Abs(vehicle.ForwardSpeed) < 0.1f));
            Assert.That(Time.time, Is.LessThan(giveUp), "all come to rest");
        }

        /// <summary>Presses buttons for a frame, one after the other, so that the game notices them like real ones.</summary>
        IEnumerator Tap(params ButtonControl[] buttons)
        {
            foreach (var button in buttons) yield return Push(button);
        }

        IEnumerator Push(ButtonControl button)
        {
            // The directions of a stick are not buttons of their own.
            if (button.parent is StickControl stick)
                devices.Set(stick, button == stick.up ? Vector2.up : button == stick.down ? Vector2.down : button == stick.left ? Vector2.left : Vector2.right, queueEventOnly: true);
            else devices.Press(button, queueEventOnly: true);
            yield return null;
            if (button.parent is StickControl released) devices.Set(released, Vector2.zero, queueEventOnly: true);
            else devices.Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        static int Joined => TestScene.AllShown("vehicle").Length;

        /// <summary>Those that are shown in the menu, from left to right.</summary>
        static Vehicle[] Vehicles() => Object.FindObjectsByType<Vehicle>().OrderBy(vehicle => vehicle.transform.position.x).ToArray();

        static IReadOnlyList<Vehicle> Players => Object.FindAnyObjectByType<LocalPlayers>().Vehicles;

        static (VehicleModel model, PlayerMarker marker) LookOf(Vehicle vehicle) => (vehicle.Model, vehicle.GetComponent<MarkerBearer>().Marker);

        static string Selected => TestScene.Selected;

        /// <summary>Which page of the menu this is.</summary>
        static string Step => TestScene.Screen.Query<Label>("step").Where(step => TestScene.IsShown(step) && step.ClassListContains("here")).First()?.text;

        static string ValueOf(string option) =>
            TestScene.Screen.Query("row").ToList().First(row => row.Q<Label>("caption").text == option).Q<Label>("value").text;

        static string HelpPage => TestScene.Shown("help-heading");

        static InputActionAsset ActionsOfGame() => Resources.FindObjectsOfTypeAll<InputActionAsset>().First(asset => asset.name == "InputSystem_Actions" && UnityEditor.AssetDatabase.Contains(asset));

        IEnumerator OpenHelp()
        {
            if (NetworkPlay.Together)
            {
                yield return JoinAlone();
                yield return Select(Texts.Get("menu.help"));
            }
            else yield return SelectTile(Texts.Get("menu.help"));
            yield return Tap(keyboard.spaceKey);
        }

        IEnumerator OpenPreferences()
        {
            yield return NetworkPlay.Together ? Select(Texts.Get("menu.preferences")) : SelectTile(Texts.Get("menu.preferences"));
            yield return Tap(keyboard.spaceKey);
        }

        static string[] AllTexts() => TestScene.Screen.Query<Label>().Where(TestScene.IsShown).ToList().Select(label => label.text).ToArray();
    }
}
