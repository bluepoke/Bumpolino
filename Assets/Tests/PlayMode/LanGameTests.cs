using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Networking;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>
    /// Opens and finds games on the LAN from the menu and races as the Host, in real time. There can't be a second PC in
    /// the same process, so only what this one sees is tested here.
    /// </summary>
    public class LanGameTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad[] gamepads;
        LanBeacon otherHost;

        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            devices.Setup();
            gamepads = Enumerable.Range(0, 2).Select(_ => InputSystem.AddDevice<Gamepad>()).ToArray();
            RaceSetup.Current = null;
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Leave()
        {
            otherHost?.Dispose();
            otherHost = null;
            NetworkPlay.Current.Leave();
            yield return null;
            devices.TearDown();
            TestSetup.Reset();
        }

        [UnityTest]
        public IEnumerator Games_on_the_LAN_appear_in_the_list_and_disappear_again()
        {
            yield return LookForGames();
            Assert.That(TestScene.Shown("notice"), Does.StartWith("Looking for games"));
            otherHost = LanBeacon.TryOpen();
            yield return AnswerAs(new OpenGame("Kitchen", "", 7979, 3, false), 1.5f);
            Assert.That(Rows(), Does.Contain("Kitchen: 3/8"));
            Assert.That(NetworkPlay.Current.LanGames.Count, Is.EqualTo(1), "once, however many ways there are to it");
            yield return AnswerAs(new OpenGame("Kitchen", "", 7979, 5, true), 1.5f);
            Assert.That(Rows(), Does.Contain("Kitchen: 5/8, underway"));

            otherHost.Dispose();
            yield return new WaitForSeconds(4f);
            Assert.That(NetworkPlay.Current.LanGames, Is.Empty);
        }

        [UnityTest]
        public IEnumerator A_game_without_room_for_everybody_here_says_so_and_is_not_joined([Values(7, 8)] int players)
        {
            yield return LookForGames();
            otherHost = LanBeacon.TryOpen();
            yield return AnswerAs(new OpenGame("Kitchen", "", 7979, players, false), 1.5f);
            Assert.That(Rows()[0], players == 8 ? Does.EndWith(", full") : Does.Not.Contain("full"));
            yield return Tap(gamepads[0].dpad.up);
            Assert.That(Selected, Is.EqualTo("Kitchen"));
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("notice"), Is.EqualTo("This game has no room for 2 Players"));
            Assert.That(NetworkPlay.Current.IsJoining, Is.False);
        }

        [UnityTest]
        public IEnumerator Whoever_opens_a_game_sees_everybody_in_it_and_can_close_it()
        {
            yield return OpenGame();
            Assert.That(NetworkPlay.Together.IsLeader, Is.True);
            Assert.That(TestScene.AllShown("lobby-player-name"), Is.EqualTo(new[] { "Player 1", "Player 2" }));
            Assert.That(TestScene.AllShown("lobby-player-state"), Is.All.EqualTo("Ready!"));
            Assert.That(Rows().Select(row => row.Split(':')[0]), Is.EqualTo(new[] { "View", "Start the Race", "Change the mode", "Change the options", "Preferences", "Help", "Close the LAN game" }));
            Assert.That(Selected, Does.StartWith("Start "));

            yield return Tap(gamepads[1].buttonEast);
            Assert.That(NetworkPlay.Together, Is.Not.Null, "stays open while they choose again");
            Assert.That(NetworkPlay.Current.AreAllReady, Is.False);
            yield return Tap(gamepads[0].dpad.down);
            Assert.That(NetworkPlay.Current.Players[0].Marker, Is.EqualTo(2), "the others see what is chosen");
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            yield return Tap(gamepads[0].dpad.up, gamepads[0].dpad.up, gamepads[0].buttonSouth);
            Assert.That(NetworkPlay.Together, Is.Null);
            Assert.That(Rows(), Is.EqualTo(new[] { "Open a new game", "Back" }));
        }

        [UnityTest]
        public IEnumerator Nobody_has_to_wait_for_a_Host_that_does_not_answer()
        {
            yield return LookForGames();
            otherHost = LanBeacon.TryOpen();
            // Nobody listens there.
            yield return AnswerAs(new OpenGame("Kitchen", "", 9, 1, false), 1.5f);
            yield return Tap(gamepads[0].dpad.up, gamepads[0].buttonSouth);
            Assert.That(TestScene.Shown("notice"), Does.StartWith("Connecting"));
            yield return Tap(gamepads[0].buttonEast);
            Assert.That(NetworkPlay.Current.IsJoining, Is.False);
        }

        [UnityTest]
        public IEnumerator The_Host_races_with_Bots_over_the_network_and_everybody_comes_back_to_the_lobby()
        {
            yield return OpenGame(laps: 2);
            NetworkPlay.Current.Options.Weather = WeatherChoice.Rain;
            // Only the Host decides in which language the Bots have their names.
            Texts.Language = "German";
            var namesOfBots = Texts.BotNames;
            var chosen = NetworkPlay.Current.Players.Select(player => player.Marker).ToArray();
            yield return StartRace();
            Texts.Language = "English";
            yield return null;
            var race = Object.FindAnyObjectByType<Race>();
            var players = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            Assert.That(race.Standings.Count, Is.EqualTo(8), "Bots fill the free places");
            Assert.That(Object.FindObjectsByType<Vehicle>().All(vehicle => vehicle.GetComponent<GhostObject>()), Is.True, "all of them are shared");
            Assert.That(Object.FindObjectsByType<Obstacle>().Where(obstacle => obstacle.NetworkVersion).All(obstacle => obstacle.GetComponent<GhostObject>()), Is.True, "and so is what they can push");
            Assert.That(players.Select(race.MarkerOf), Is.EqualTo(chosen));
            Assert.That(players.Select(Object.FindAnyObjectByType<LocalPlayers>().GamepadOf), Is.EqualTo(gamepads), "each rumbles for its own Vehicle");
            Assert.That(race.Standings.Select(vehicle => vehicle.GetComponent<MarkerBearer>().Marker).Distinct().Count(), Is.EqualTo(8));
            var bots = race.Standings.Where(vehicle => race.PlayerNumberOf(vehicle) == null).ToArray();
            Assert.That(bots.Select(race.NameOf), Is.Unique.And.SubsetOf(namesOfBots));
            foreach (var shared in Object.FindObjectsByType<NetworkVehicle>())
                Assert.That(shared.Name, Is.EqualTo(race.NameOf(shared.GetComponent<Vehicle>())), "the other PCs are told");
            Assert.That(race.Configuration.Laps, Is.EqualTo(2));
            Assert.That(race.Track.Weather, Is.EqualTo(Weather.Rain));
            Assert.That(NetworkPlay.Current.AreAllReady, Is.True);
            Assert.That(TestScene.AllShown("lap"), Is.EqualTo(new[] { "Lap 1/2", "Lap 1/2" }));
            Assert.That(TestScene.Shown("clock"), Does.StartWith("The Race starts in"));

            var starts = race.Standings.ToDictionary(vehicle => vehicle, vehicle => vehicle.transform.position);
            devices.Set(gamepads[1].rightTrigger, 1f);
            yield return WaitUntil(() => race.Clock.Phase == RacePhase.Lights, 6f);
            Assert.That(starts.All(start => Vector3.Distance(start.Key.transform.position, start.Value) < 0.5f), Is.True, "nobody drives before the green light");
            yield return WaitUntil(() => race.Clock.IsRunning, 6f);
            // Some first have to get around the one who stands still.
            yield return new WaitForSeconds(5f);
            Assert.That(starts.Where(start => start.Key != players[0]).Count(start => Vector3.Distance(start.Key.transform.position, start.Value) > 10f), Is.GreaterThanOrEqualTo(6));
            var driven = players.Select(vehicle => Vector3.Distance(vehicle.transform.position, starts[vehicle])).ToArray();
            // A Bot may push the one who stands in its way.
            Assert.That(driven[1], Is.GreaterThan(driven[0] + 5f), "only whoever accelerates");
            Assert.That(race.ProgressOf(players[1]).Fuel, Is.LessThan(1f));

            NetworkPlay.Current.EndRace();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Menu", 10f);
            yield return null;
            yield return null;
            Assert.That(NetworkPlay.Together, Is.Not.Null, "stays open");
            Assert.That(NetworkPlay.Current.Players.Select(player => player.Marker), Is.EqualTo(chosen));
            Assert.That(NetworkPlay.Current.AreAllReady, Is.False, "everybody can choose something else");

            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            yield return Tap(gamepads[0].dpad.down, gamepads[0].dpad.down, gamepads[0].buttonSouth);
            yield return Tap(gamepads[0].dpad.up, gamepads[0].dpad.up, gamepads[0].dpad.up, gamepads[0].dpad.right);
            Assert.That(Rows(), Does.Contain("Laps: < 3 >"));
            Assert.That(NetworkPlay.Current.Options.Laps, Is.EqualTo(3), "still counts for everybody");
        }

        [UnityTest]
        public IEnumerator Vehicles_swap_places_in_a_network_game()
        {
            yield return OpenGame();
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            yield return new WaitForSeconds(3f);
            var powerUps = race.Standings.Select(vehicle => vehicle.GetComponent<PowerUps>()).ToArray();
            foreach (var one in powerUps) one.Accept(default);
            // Only one of them, so that there is only one Swap.
            powerUps.Last().TryCollect(PowerUp.Swap);
            var last = new Vector3[powerUps.Length];
            for (var until = Time.time + 10f; Time.time < until && powerUps.All(one => one.State.Swaps == 0);)
            {
                for (var i = 0; i < powerUps.Length; i++) last[i] = powerUps[i].transform.position;
                yield return null;
            }
            var swapped = Enumerable.Range(0, powerUps.Length).Where(i => powerUps[i].State.Swaps == 1).ToArray();
            Assert.That(swapped, Has.Length.EqualTo(2), "a Bot uses it");
            var (first, other) = (swapped[0], swapped[1]);
            var atMost = 40f * Time.deltaTime + 1f;
            Assert.That(Vector3.Distance(powerUps[first].transform.position, last[other]), Is.LessThan(atMost));
            Assert.That(Vector3.Distance(powerUps[other].transform.position, last[first]), Is.LessThan(atMost));
        }

        [UnityTest]
        public IEnumerator A_Bot_takes_over_when_nothing_comes_from_a_PC_any_more()
        {
            yield return OpenGame(bots: false);
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            var lost = Object.FindObjectsByType<NetworkVehicle>().First(vehicle => vehicle.LocalPlayer == 1);
            devices.Set(gamepads[1].rightTrigger, 1f);
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            yield return new WaitForSeconds(1f);

            // As if it belonged to a PC that is gone.
            var marker = lost.Place;
            lost.Assign(marker, new NetworkId { Value = 99 }, 1);
            var last = lost.transform.position;
            for (var until = Time.time + 8f; Time.time < until;)
            {
                yield return null;
                Assert.That(Vector3.Distance(lost.transform.position, last), Is.LessThan(40f * Time.deltaTime + 2f), "no jump");
                last = lost.transform.position;
            }
            var vehicle = lost.GetComponent<Vehicle>();
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(5f));
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.GreaterThanOrEqualTo(2), "drives around the Track");
            Assert.That(race.PlayerNumberOf(vehicle), Is.EqualTo(2), "still counts for the Player");

            // It was only a bad connection.
            devices.Set(gamepads[1].rightTrigger, 0f);
            var before = vehicle.ForwardSpeed;
            lost.Assign(marker, Netcode.LocalConnection.NetworkId, 1);
            yield return new WaitForSeconds(3f);
            Assert.That(vehicle.ForwardSpeed, Is.LessThan(0.6f * before), "the Player drives again, and lets it roll");
        }

        [UnityTest]
        public IEnumerator After_a_network_Race_the_Host_can_race_again()
        {
            yield return OpenGame(laps: 1, bots: false, isNamed: true);
            Assert.That(NetworkPlay.Current.Players.Select(player => player.Name), Is.EqualTo(new[] { "A", "" }));
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            yield return FinishRace(race);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return WaitUntil(() => TestScene.Shown("awards-continue") != "", 12f);
            Assert.That(TestScene.AllShown("award-player-name"), Is.EqualTo(new[] { "A", "Player 2" }));
            Assert.That(Object.FindObjectsByType<NetworkVehicle>().Select(vehicle => vehicle.Award), Is.All.Not.EqualTo(Award.None), "the other PCs are told");
            yield return Tap(gamepads[1].buttonSouth);
            yield return WaitUntil(() => TestScene.Shown("again") != "", 10f);
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "1st, A, Finished!", "2nd, Player 2, Finished!" }));
            Assert.That(TestScene.Shown("menu"), Is.EqualTo("Back to the Lobby"));

            yield return Tap(gamepads[0].buttonSouth);
            yield return WaitUntil(() => race == null && Object.FindAnyObjectByType<LocalPlayers>() is { } players && players.Vehicles.Count == 2, 15f);
            var next = Object.FindAnyObjectByType<Race>();
            Assert.That(next.Clock.Phase, Is.EqualTo(RacePhase.Gathering));
            Assert.That(next.Standings.Select(next.NameOf), Is.EquivalentTo(new[] { "A", "" }));
            Assert.That(Object.FindObjectsByType<NetworkVehicle>().Length, Is.EqualTo(2), "none are left over");
        }

        [UnityTest]
        public IEnumerator The_game_goes_on_beneath_the_Highlights_and_the_Host_can_skip_them_and_race_again()
        {
            yield return OpenGame(laps: 1, bots: false, highlights: true);
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            var players = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            Assert.That(players[0].GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);
            yield return new WaitForSeconds(2.5f);
            players[0].GetComponent<Ejection>().CutShort();
            yield return FinishRace(race);
            yield return WaitUntil(() => Highlights.AreShown, 6f);
            Assert.That(TestScene.Results(), Is.Empty);
            var clock = race.Clock.SecondsInPhase;
            yield return new WaitForSeconds(1.5f);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(race.Clock.SecondsInPhase, Is.EqualTo(clock + 1.5f).Within(0.3f));
            Assert.That(Highlights.AreShown, Is.True);

            yield return Tap(gamepads[1].buttonSouth);
            Assert.That(Highlights.AreShown, Is.False);
            Assert.That(TestScene.Results().Length, Is.EqualTo(2));
            yield return WaitUntil(() => TestScene.Shown("again") != "" || TestScene.Shown("awards-continue") != "", 12f);
            if (TestScene.Shown("again") == "") yield return Tap(gamepads[1].buttonSouth);
            yield return WaitUntil(() => TestScene.Shown("again") != "", 10f);
            yield return Tap(gamepads[0].buttonSouth);
            yield return WaitUntil(() => race == null && Object.FindAnyObjectByType<LocalPlayers>() is { } next && next.Vehicles.Count == 2, 15f);
        }

        [UnityTest]
        public IEnumerator A_Cup_goes_on_from_Track_to_Track()
        {
            yield return OpenGame(laps: 1, bots: false, isCup: true);
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            yield return FinishRace(race);
            yield return WaitUntil(() => TestScene.Shown("again") != "", 10f);
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Next Race"));
            Assert.That(TestScene.AllShown("points"), Is.EqualTo(new[] { "10", "8" }));

            yield return Tap(gamepads[0].buttonSouth);
            yield return WaitUntil(() => race == null && Object.FindAnyObjectByType<LocalPlayers>() is { } players && players.Vehicles.Count == 2, 15f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("City"));
            var next = Object.FindAnyObjectByType<Race>();
            var vehicles = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            Assert.That(vehicles.Select(next.CupPointsOf), Is.EqualTo(new[] { 10, 8 }));
            Assert.That(RaceSetup.Current.Stage?.Race, Is.EqualTo(2));

            NetworkPlay.Current.EndRace();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Menu", 10f);
            Assert.That(NetworkPlay.Current.Options.IsCup, Is.True, "still set for the next one");
        }

        [UnityTest]
        public IEnumerator A_Cup_of_Derbies_goes_on_from_Arena_to_Arena_and_all_PCs_know_the_points()
        {
            yield return OpenGame(isCup: true, contest: ContestKind.Derby);
            yield return StartRace();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Scrapyard"));
            var derby = Object.FindAnyObjectByType<Derby>();
            Assert.That(derby.Standings.Count, Is.EqualTo(8), "Bots fill the free places");
            Assert.That(TestScene.Shown("clock"), Does.StartWith("Cup, Derby 1 of 2\nThe Derby starts in"));
            Assert.That(Object.FindObjectsByType<Obstacle>().Where(obstacle => obstacle.NetworkVersion).All(obstacle => obstacle.GetComponent<GhostObject>()), Is.True, "what can be pushed is shared");
            yield return WaitUntil(() => derby.Clock.IsRunning, 12f);
            yield return WaitUntil(() => derby.Standings.Sum(vehicle => derby.ScoreOf(vehicle).Points) > 5, 25f);
            // It lasts too long to wait for all of it.
            derby.Accept(new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = DerbyRules.SecondsOfDerby - 0.5f }, DerbyRules.SecondsOfDerby - 0.5f, 0f);
            yield return WaitUntil(() => derby.Clock.Phase == RacePhase.Over, 5f);
            yield return null;
            yield return null;
            foreach (var shared in Object.FindObjectsByType<NetworkVehicle>())
                Assert.That(shared.DerbyScore, Is.EqualTo(derby.ScoreOf(shared.GetComponent<Vehicle>())), "the other PCs are told");
            yield return WaitUntil(() => TestScene.Results().Length == 8, 5f);
            Assert.That(TestScene.Results()[0], Does.EndWith($"Points: {derby.ScoreOf(derby.Standings[0]).Points}"));
            yield return WaitUntil(() => TestScene.Shown("again") != "", 12f);
            Assert.That(TestScene.Shown("again"), Is.EqualTo("Next Derby"));

            yield return Tap(gamepads[0].buttonSouth);
            yield return WaitUntil(() => derby == null && Object.FindAnyObjectByType<LocalPlayers>() is { } players && players.Vehicles.Count == 2, 15f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("BumperCarRink"));
            Assert.That(Object.FindAnyObjectByType<Derby>().Standings.Select(Object.FindAnyObjectByType<Derby>().CupPointsOf), Is.EquivalentTo(new[] { 10, 8, 6, 5, 4, 3, 2, 1 }), "by position");
        }

        [UnityTest]
        public IEnumerator A_Bot_takes_over_in_a_Derby_and_keeps_the_points()
        {
            yield return OpenGame(bots: false, contest: ContestKind.Derby);
            yield return StartRace();
            var derby = Object.FindAnyObjectByType<Derby>();
            var lost = Object.FindObjectsByType<NetworkVehicle>().First(vehicle => vehicle.LocalPlayer == 1);
            var vehicle = lost.GetComponent<Vehicle>();
            yield return WaitUntil(() => derby.Clock.IsRunning, 12f);
            derby.Accept(vehicle, new DerbyScore { Points = 7, CrashesCaused = 1, ReachedAt = 1f });

            // As if it belonged to a PC that is gone.
            lost.Assign(lost.Place, new NetworkId { Value = 99 }, 1);
            yield return WaitUntil(() => derby.ScoreOf(vehicle).Points > 7, 25f);
            Assert.That(derby.PlayerNumberOf(vehicle), Is.EqualTo(2), "still counts for the Player");
            Assert.That(derby.ScoreOf(vehicle).CrashesCaused, Is.GreaterThanOrEqualTo(1));
        }

        [UnityTest]
        public IEnumerator The_Host_shares_the_Ball_the_Teams_and_the_Goals_of_Autoball()
        {
            yield return OpenGame(contest: ContestKind.Autoball);
            yield return StartRace();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Stadium"));
            var autoball = Object.FindAnyObjectByType<Autoball>();
            Assert.That(autoball.Standings.Count, Is.EqualTo(4), "Bots fill the free places");
            Assert.That(Object.FindObjectsByType<Ball>().Length, Is.EqualTo(1));
            Assert.That(autoball.Ball.GetComponent<GhostObject>(), Is.Not.Null, "it is shared");
            yield return WaitUntil(() => TestScene.Shown("clock").StartsWith("Stripes 0 : 0 Dots"), 14f);

            autoball.Ball.PlaceAt(autoball.GoalOf(Team.Dots) + Vector3.right * 2f, 0f);
            yield return WaitUntil(() => autoball.Game.GoalsOfStripes == 1, 2f);
            Assert.That(autoball.Game.Stage, Is.EqualTo(AutoballStage.Cheering));
            yield return null;
            Assert.That(TestScene.Shown("clock"), Is.EqualTo("Stripes 1 : 0 Dots\nGoal!"));
            foreach (var shared in Object.FindObjectsByType<NetworkVehicle>())
                Assert.That(shared.AutoballScore, Is.EqualTo(autoball.ScoreOf(shared.GetComponent<Vehicle>())), "the other PCs are told");
            yield return WaitUntil(() => autoball.Game.Stage == AutoballStage.KickOff, 4f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.ProjectOnPlane(autoball.Ball.transform.position - autoball.Arena.Middle, Vector3.up).magnitude, Is.LessThan(0.5f));
            Assert.That(autoball.Standings, Has.All.Matches<Vehicle>(vehicle => vehicle.IsHeld));
            yield return WaitUntil(() => autoball.Game.Stage == AutoballStage.Playing, 5f);
            yield return WaitUntil(() => autoball.Standings.Any(vehicle => vehicle.ForwardSpeed > 5f), 5f);
        }

        [UnityTest]
        public IEnumerator Everybody_plays_for_the_Team_that_they_have_chosen_and_so_does_a_Bot_that_takes_over()
        {
            yield return OpenGame(bots: false, contest: ContestKind.Autoball);
            Assert.That(NetworkPlay.Current.Players.Select(player => player.Team), Is.EqualTo(new Team?[] { Team.Stripes, Team.Dots }));
            yield return ChangeTeamOf(2);
            Assert.That(NetworkPlay.Current.Players.Select(player => player.Team), Is.All.EqualTo(Team.Stripes));
            Assert.That(TestScene.Shown("notice"), Does.StartWith("Without Bots"));
            yield return ChangeTeamOf(1);
            Assert.That(TestScene.Shown("notice"), Is.Empty);
            for (var i = 0; i < 20 && !Selected.StartsWith("Start "); i++) yield return Tap(gamepads[0].dpad.down);
            yield return StartRace();
            var autoball = Object.FindAnyObjectByType<Autoball>();
            var players = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            Assert.That(players.Select(autoball.TeamOf), Is.EqualTo(new[] { Team.Dots, Team.Stripes }));
            yield return WaitUntil(() => autoball.Clock.IsRunning, 12f);

            // As if it belonged to a PC that is gone.
            var lost = players[1].GetComponent<NetworkVehicle>();
            lost.Assign(lost.Place, new NetworkId { Value = 99 }, 1);
            var hasTouched = false;
            autoball.Ball.Touched += vehicle => hasTouched |= vehicle == players[1];
            yield return WaitUntil(() => hasTouched, 12f);
            Assert.That((autoball.TeamOf(players[1]), autoball.PlayerNumberOf(players[1])), Is.EqualTo((Team.Stripes, (int?)2)));
            // Nothing is in its way.
            players[0].PlaceAt(autoball.Arena.Inside(autoball.Arena.Middle + new Vector3(-99f, 0.75f, -99f), 3f), Quaternion.identity);
            // A clear shot, as a Bot alone can take minutes for a Goal from anywhere.
            var toGoal = Vector3.ProjectOnPlane(autoball.GoalOf(Team.Dots) - autoball.Arena.Middle, Vector3.up).normalized;
            var shot = autoball.GoalOf(Team.Dots) - toGoal * 12f;
            autoball.Ball.PlaceAt(shot, 0f);
            players[1].PlaceAt(new Vector3(shot.x, autoball.Arena.Middle.y + 0.75f, shot.z) - toGoal * 12f, Quaternion.LookRotation(toGoal));
            yield return WaitUntil(() => autoball.Game.GoalsOfStripes == 1, 10f);
            Assert.That(autoball.ScoreOf(players[1]).Goals, Is.EqualTo(1), "for its own Team");

            IEnumerator ChangeTeamOf(int player)
            {
                for (var i = 0; i < 20 && Selected != $"Team of Player {player}"; i++) yield return Tap(gamepads[0].dpad.up);
                yield return Tap(gamepads[0].dpad.right);
            }
        }

        [UnityTest]
        public IEnumerator A_Knockout_goes_on_until_one_is_left_and_a_Bot_takes_over_for_a_lost_PC()
        {
            yield return OpenGame(isCup: true, contest: ContestKind.Knockout);
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            Assert.That((race.Kind, race.Laps, RaceSetup.Current.Stage), Is.EqualTo((ContestKind.Knockout, 7, (CupStage?)null)), "without a Cup");
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            var players = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            var lost = players[1].GetComponent<NetworkVehicle>();
            lost.Assign(lost.Place, new NetworkId { Value = 99 }, 1);
            yield return WaitUntil(() => players[1].ForwardSpeed > 5f, 12f);

            // All but the first Player get around the Track.
            yield return Lead(race, race.Standings.Where(vehicle => vehicle != players[0]).ToArray());
            yield return WaitUntil(() => players[0].IsOut, 3f);
            Assert.That(race.PositionOf(players[0]), Is.EqualTo(8));
            Assert.That(race.StillIn.Count(), Is.EqualTo(7));
            devices.Set(gamepads[0].rightTrigger, 1f);
            var place = players[0].transform.position;
            yield return new WaitForSeconds(1f);
            Assert.That(players[0].Input.Throttle, Is.EqualTo(1f).Within(0.01f), "is still known");
            Assert.That(Vector3.Distance(players[0].transform.position, place), Is.LessThan(0.01f));
            Assert.That(race.PlayerNumberOf(players[1]), Is.EqualTo(2));

            var balloon = players[0].GetComponent<Balloon>();
            Assert.That(balloon.Above, Is.EqualTo(players[1]), "of the same PC");
            devices.Set(gamepads[0].leftStick, Vector2.right);
            yield return WaitUntil(() => balloon.Above != players[1], 1f);
            yield return WaitUntil(() => balloon.ShareOfTomato == 1f, 3f);
            devices.Press(gamepads[0].buttonSouth);
            yield return WaitUntil(() => Tomato.All.Count == 1, 1f);
            var tomato = Tomato.All[0];
            Assert.That(tomato.GetComponent<GhostObject>(), Is.Not.Null, "it is shared");
            Assert.That(tomato.Thrower, Is.EqualTo(race.MarkerOf(players[0])));
            yield return WaitUntil(() => tomato.HasLanded, 1.5f);
            yield return WaitUntil(() => Tomato.All.Count == 0, 6f);

            // Now the one of the lost PC.
            yield return Lead(race, race.StillIn.Where(vehicle => vehicle != players[1]).ToArray());
            yield return WaitUntil(() => players[1].IsOut, 3f);
            Assert.That(race.PositionOf(players[1]), Is.EqualTo(7));
            Assert.That(race.Clock.IsRunning, Is.True);
        }

        /// <summary>Carries Vehicles once around the Track, close behind each other.</summary>
        static IEnumerator Lead(Race race, Vehicle[] vehicles)
        {
            const int metresPerStep = 4;
            const int metresBetween = 6;
            var line = race.Track.CentreLine;
            var end = line.Count + 8 + vehicles.Length * metresBetween;
            for (var i = -2; i <= end; i += metresPerStep)
            {
                for (var k = 0; k < vehicles.Length; k++)
                {
                    var point = (i - k * metresBetween + line.Count) % line.Count;
                    vehicles[k].PlaceAt(line[point] + Vector3.up * 0.75f, Quaternion.LookRotation(race.Track.ForwardAt(point)));
                }
                // A step has to see each place.
                yield return new WaitForSeconds(1.5f / 60f);
            }
        }

        [UnityTest]
        public IEnumerator Whoever_pauses_drives_no_more_and_can_end_the_Race_or_the_game([Values] bool endsGame)
        {
            yield return OpenGame(bots: false);
            yield return StartRace();
            var race = Object.FindAnyObjectByType<Race>();
            var players = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            yield return WaitUntil(() => race.Clock.IsRunning, 12f);
            devices.Set(gamepads[1].rightTrigger, 1f);
            yield return new WaitForSeconds(1.5f);
            var speed = players[1].ForwardSpeed;
            Assert.That(speed, Is.GreaterThan(5f));

            yield return Tap(gamepads[0].startButton);
            var clock = race.Clock.SecondsInPhase;
            yield return new WaitForSeconds(1.5f);
            Assert.That(race.Clock.SecondsInPhase, Is.GreaterThan(clock + 1f), "the Race goes on");
            Assert.That(players[1].ForwardSpeed, Is.LessThan(speed), "nobody here accelerates");
            Assert.That(TestScene.AllShown("pause-option"), Is.EqualTo(new[] { "Continue", "Back to the Lobby", "Close the LAN game" }));

            yield return Tap(gamepads[0].dpad.down);
            if (endsGame) yield return Tap(gamepads[0].dpad.down);
            yield return Tap(gamepads[0].buttonSouth);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Menu", 10f);
            yield return null;
            yield return null;
            Assert.That(NetworkPlay.Together, endsGame ? Is.Null : Is.Not.Null);
            Assert.That(NetworkPlay.Current.LastEnd, Is.Null);
        }

        /// <param name="isNamed">Whether the first Player is called "A".</param>
        IEnumerator LookForGames(bool isNamed = false)
        {
            for (var i = 0; i < 6 && Selected != "LAN game"; i++) yield return Tap(i == 0 ? gamepads[0].dpad.down : gamepads[0].dpad.right);
            yield return Tap(gamepads[0].buttonSouth);
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            if (isNamed) yield return Tap(gamepads[0].buttonNorth, gamepads[0].buttonSouth, gamepads[0].dpad.down, gamepads[0].buttonSouth);
            yield return Tap(gamepads[0].buttonSouth, gamepads[1].buttonSouth);
            Assert.That(Selected, Is.EqualTo("Open a new game"));
        }

        IEnumerator OpenGame(int laps = 5, bool bots = true, bool isCup = false, bool isNamed = false, ContestKind contest = ContestKind.Race, bool highlights = false)
        {
            var options = new GameOptions { PlayedOn = PlayedOn.Lan, IsCup = isCup, Contest = contest, Laps = laps, Bots = bots ? BotChoice.Mixed : null, HasHighlights = highlights };
            options.Save();
            yield return SceneManager.LoadSceneAsync("Menu");
            yield return null;
            yield return LookForGames(isNamed);
            yield return Tap(gamepads[0].buttonSouth);
            Assert.That(NetworkPlay.Together, Is.Not.Null);
        }

        IEnumerator StartRace()
        {
            // Too late to change something, and once is enough.
            yield return Tap(gamepads[0].buttonSouth, gamepads[0].buttonSouth, gamepads[0].dpad.down, gamepads[1].buttonEast);
            yield return WaitUntil(() => Object.FindAnyObjectByType<LocalPlayers>() is { } players && players.Vehicles.Count == 2, 15f);
            yield return null;
        }

        /// <summary>Answers everybody who asks for a while, like a Host on another PC.</summary>
        IEnumerator AnswerAs(OpenGame game, float seconds)
        {
            for (var until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;)
            {
                otherHost.Answer(game);
                yield return null;
            }
        }

        /// <summary>Carries both Players around the Track, one ahead of the other.</summary>
        static IEnumerator FinishRace(Race race)
        {
            const int metresPerStep = 4;
            var line = race.Track.CentreLine;
            var players = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            for (var i = -2; i <= line.Count + 24; i += metresPerStep)
            {
                for (var player = 0; player < 2; player++)
                {
                    var place = Mathf.Min(i - player * 12, line.Count + 8 - player * 6);
                    var point = (place + line.Count) % line.Count;
                    players[player].PlaceAt(line[point] + Vector3.up * 0.75f, Quaternion.LookRotation(race.Track.ForwardAt(point)));
                }
                // A step has to see each place.
                yield return new WaitForSeconds(1.5f / 60f);
            }
            yield return new WaitForSeconds(0.2f);
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            var until = Time.realtimeSinceStartup + seconds;
            yield return new WaitUntil(() => condition() || Time.realtimeSinceStartup > until);
            Assert.That(condition(), Is.True, "takes too long");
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

        static string Selected => TestScene.Selected;

        static string[] Rows() => TestScene.Screen.Query("row").Where(TestScene.IsShown).ToList()
            .Select(row => string.Join(": ", row.Query<Label>().ToList().Select(part => part.text))).ToArray();
    }
}
