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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Joins the Race with virtual gamepads and a keyboard, in real time.</summary>
    public class JoiningTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad[] gamepads;
        Keyboard keyboard;
        LocalPlayers players;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            devices.Setup();
            gamepads = Enumerable.Range(0, 3).Select(_ => InputSystem.AddDevice<Gamepad>()).ToArray();
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("RaceCircuit");
            TestScene.LeaveOutBots();
            players = Object.FindAnyObjectByType<LocalPlayers>();
        }

        [TearDown]
        public void RemoveDevices() => devices.TearDown();

        [UnityTest]
        public IEnumerator Two_gamepads_and_a_shared_keyboard_bring_in_four_Players()
        {
            Assert.That(players.Vehicles, Is.Empty, "nobody has joined yet");
            Assert.That(Object.FindObjectsByType<Vehicle>(), Is.Empty);

            yield return Tap(gamepads[0].buttonSouth);
            yield return Tap(keyboard.enterKey);
            yield return Tap(gamepads[1].startButton);
            yield return Tap(keyboard.spaceKey);

            Assert.That(players.Vehicles.Count, Is.EqualTo(4));
            Assert.That(players.Vehicles.Select(vehicle => vehicle.GetComponent<MarkerBearer>().Marker).Distinct().Count(), Is.EqualTo(4), "each has its own Player Marker");
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            yield return AssertDrivesAlone(0, gamepads[0].rightTrigger);
            yield return AssertDrivesAlone(1, keyboard.upArrowKey);
            yield return AssertDrivesAlone(2, gamepads[1].rightTrigger);
            yield return AssertDrivesAlone(3, keyboard.wKey);
        }

        [UnityTest]
        public IEnumerator Joining_places_everybody_behind_the_start_line_with_room_between_them()
        {
            foreach (var button in new ButtonControl[] { gamepads[0].buttonSouth, gamepads[1].buttonSouth, gamepads[2].buttonSouth, keyboard.spaceKey })
                yield return Tap(button);
            yield return new WaitForSeconds(0.3f);

            var track = Object.FindAnyObjectByType<Track>();
            var start = track.Checkpoints[0];
            var places = players.Vehicles.Select(vehicle => vehicle.transform.position).ToArray();
            Assert.That(places.Length, Is.EqualTo(4));
            foreach (var place in places)
            {
                Assert.That(Vector3.Dot(place - start.Position, start.Forward), Is.InRange(-20f, -3f), "behind the line, in front of the Checkpoint before it");
                Assert.That(track.IsBesideRoad(place), Is.False);
                Assert.That(places.Where(other => other != place).Min(other => Vector3.Distance(other, place)), Is.GreaterThan(4f));
            }
        }

        [UnityTest]
        public IEnumerator Nobody_joins_twice_and_a_fifth_Player_finds_no_room()
        {
            yield return Tap(gamepads[0].buttonSouth);
            yield return Tap(gamepads[0].buttonSouth);
            yield return Tap(gamepads[0].startButton);
            Assert.That(players.Vehicles.Count, Is.EqualTo(1));

            foreach (var button in new ButtonControl[] { gamepads[1].buttonSouth, gamepads[2].buttonSouth, keyboard.spaceKey, keyboard.enterKey })
                yield return Tap(button);
            Assert.That(players.Vehicles.Count, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator The_screen_says_how_to_join_as_long_as_there_is_room()
        {
            yield return null;
            Assert.That(Hint(), Does.Contain("Space").And.Contain("Enter"));

            foreach (var button in new ButtonControl[] { gamepads[0].buttonSouth, gamepads[1].buttonSouth, gamepads[2].buttonSouth })
                yield return Tap(button);
            Assert.That(Hint(), Is.Not.Empty);

            yield return Tap(keyboard.spaceKey);
            Assert.That(Hint(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Steering_before_the_start_chooses_one_of_the_four_Vehicles()
        {
            yield return Tap(gamepads[0].buttonSouth);
            yield return Tap(keyboard.spaceKey);
            var first = players.Vehicles[0].Model;
            Assert.That(TestScene.AllShown("lap"), Has.All.Contains(first.name), "says what they have");
            Assert.That(TestScene.Shown("choose"), Is.Not.Empty);

            var seen = new List<VehicleModel> { first };
            for (var i = 0; i < 3; i++)
            {
                yield return Tap(keyboard.dKey);
                seen.Add(players.Vehicles[1].Model);
                Assert.That(TestScene.AllShown("lap")[1], Does.Contain(seen.Last().name));
            }
            Assert.That(seen.Distinct().Count(), Is.EqualTo(4));
            Assert.That(players.Vehicles[0].Model, Is.EqualTo(first), "only their own");

            yield return Tap(keyboard.dKey);
            Assert.That(players.Vehicles[1].Model, Is.EqualTo(first), "starts over");
            yield return Tap(keyboard.aKey);
            Assert.That(players.Vehicles[1].Model, Is.EqualTo(seen.Last()), "and back again");
        }

        [UnityTest]
        public IEnumerator Holding_the_stick_changes_the_Vehicle_only_once()
        {
            yield return Tap(gamepads[0].buttonSouth);
            var first = players.Vehicles[0].Model;

            devices.Set(gamepads[0].leftStick, Vector2.right);
            yield return null;
            var second = players.Vehicles[0].Model;
            for (var i = 0; i < 5; i++) yield return null;

            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(players.Vehicles[0].Model, Is.EqualTo(second));
        }

        [UnityTest]
        public IEnumerator Joining_while_steering_does_not_change_the_Vehicle()
        {
            yield return Tap(gamepads[0].buttonSouth);
            var usual = players.Vehicles[0].Model;

            devices.Set(gamepads[1].leftStick, Vector2.right);
            yield return null;
            yield return Tap(gamepads[1].buttonSouth);

            Assert.That(players.Vehicles[1].Model, Is.EqualTo(usual));
        }

        [UnityTest]
        public IEnumerator Nobody_changes_their_Vehicle_once_the_lights_are_on()
        {
            yield return Tap(keyboard.spaceKey);
            var race = Object.FindAnyObjectByType<Race>();
            while (race.Clock.Phase == RacePhase.Gathering) race.Step(0.5f);
            yield return null;
            var chosen = players.Vehicles[0].Model;

            yield return Tap(keyboard.dKey);

            Assert.That(players.Vehicles[0].Model, Is.EqualTo(chosen));
            Assert.That(TestScene.Shown("choose"), Is.Empty);
        }

        [UnityTest]
        public IEnumerator A_chosen_Vehicle_has_its_own_shape_and_keeps_its_Player_Marker()
        {
            yield return Tap(keyboard.spaceKey);
            yield return null;
            var bodywork = players.Vehicles[0].transform.Find("Look/Body");
            var shape = bodywork.GetComponent<MeshFilter>().sharedMesh;
            var colour = bodywork.GetComponent<Renderer>().sharedMaterial.color;

            yield return Tap(keyboard.dKey);

            Assert.That(bodywork.GetComponent<MeshFilter>().sharedMesh, Is.Not.EqualTo(shape));
            var paint = bodywork.GetComponent<Renderer>().sharedMaterial;
            Assert.That(paint.color, Is.EqualTo(colour));
            Assert.That(paint.GetTexture("_SymbolMap"), Is.EqualTo(players.Vehicles[0].GetComponent<MarkerBearer>().Marker.Symbol));
        }

        IEnumerator AssertDrivesAlone(int player, ButtonControl throttle)
        {
            var before = players.Vehicles.Select(vehicle => vehicle.ForwardSpeed).ToArray();
            devices.Set(throttle, 1f);
            yield return new WaitForSeconds(0.35f);
            devices.Set(throttle, 0f);

            for (var i = 0; i < before.Length; i++)
                Assert.That(players.Vehicles[i].ForwardSpeed - before[i], i == player ? Is.GreaterThan(1f) : Is.LessThan(0.2f), $"Player {i} gets faster while {player} accelerates");

            // Somebody who still rolls could push the next one.
            var giveUp = Time.time + 5f;
            yield return new WaitUntil(() => Time.time > giveUp || players.Vehicles.All(vehicle => Mathf.Abs(vehicle.ForwardSpeed) < 0.1f));
            Assert.That(Time.time, Is.LessThan(giveUp), "all come to rest");
        }

        /// <summary>Presses a button for a frame, so that the game notices it like a real one.</summary>
        IEnumerator Tap(ButtonControl button)
        {
            devices.Press(button, queueEventOnly: true);
            yield return null;
            devices.Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        static string Hint() => TestScene.Shown("join");
    }
}
