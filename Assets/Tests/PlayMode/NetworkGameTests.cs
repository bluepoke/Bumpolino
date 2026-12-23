using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Networking;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Opens a network game in the test area as the Host and plays it in real time.</summary>
    public class NetworkGameTests
    {
        const ushort Port = 7991;

        NetworkGame game;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            yield return SceneManager.LoadSceneAsync("TestArea");
            game = Object.FindAnyObjectByType<NetworkGame>();
        }

        [UnityTearDown]
        public IEnumerator Leave()
        {
            game.Leave();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Each_Player_on_the_Host_drives_their_own_Vehicle()
        {
            var first = new ScriptedControls { Input = { Throttle = 1f } };
            var second = new ScriptedControls { Input = { Throttle = -1f } };
            game.Host(Port, first, second);
            yield return new WaitForSeconds(0.2f);

            var vehicles = VehiclesInOrder();
            Assert.That(vehicles.Length, Is.EqualTo(2), "one Vehicle for each Player");
            var starts = vehicles.Select(vehicle => vehicle.transform.position.x).ToArray();
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicles[0].transform.position.x, Is.GreaterThan(starts[0] + 3f), "drives forwards");
            Assert.That(vehicles[1].transform.position.x, Is.LessThan(starts[1] - 1f), "reverses");
        }

        [UnityTest]
        public IEnumerator Drives_as_fast_as_without_a_network_game()
        {
            game.Host(Port, new ScriptedControls { Input = { Throttle = 1f } });
            yield return new WaitForSeconds(0.2f);
            var vehicle = VehiclesInOrder().Single().GetComponent<Vehicle>();
            yield return new WaitForSeconds(1.6f);

            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(vehicle.Stats.topSpeed).Within(1f));
        }

        [UnityTest]
        public IEnumerator Leaving_returns_to_driving_alone()
        {
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.2f);
            game.Leave();
            yield return new WaitForSeconds(0.2f);

            Assert.That(Object.FindObjectsByType<NetworkVehicle>(), Is.Empty);
            Assert.That(Object.FindObjectsByType<Vehicle>().Length, Is.EqualTo(1));
            Assert.That(Physics.simulationMode, Is.EqualTo(SimulationMode.FixedUpdate));
        }

        static NetworkVehicle[] VehiclesInOrder() =>
            Object.FindObjectsByType<NetworkVehicle>().OrderBy(vehicle => vehicle.Place).ToArray();

        sealed class ScriptedControls : IVehicleControls
        {
            public VehicleInput Input;
            public VehicleInput ReadInput() => Input;
        }
    }

    /// <summary>Hands the connected devices out to the Players who share a PC.</summary>
    public class SharedPCTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        PlayerDevices[] players = new PlayerDevices[0];
        Keyboard keyboard;

        [SetUp]
        public void ConnectKeyboard()
        {
            devices.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void Disconnect()
        {
            foreach (var player in players) player.Dispose();
            devices.TearDown();
        }

        [Test]
        public void Two_Players_share_the_keyboard()
        {
            players = PlayerDevices.ShareOut(Actions(), playerCount: 2);
            Assert.That(players.Length, Is.EqualTo(2));

            devices.Press(keyboard.wKey);
            InputSystem.Update();
            Assert.That(players[0].ReadInput().Throttle, Is.EqualTo(1f));
            Assert.That(players[1].ReadInput().Throttle, Is.EqualTo(0f));

            devices.Press(keyboard.rightArrowKey);
            InputSystem.Update();
            Assert.That(players[0].ReadInput().Steer, Is.EqualTo(0f));
            Assert.That(players[1].ReadInput().Steer, Is.EqualTo(1f));

            devices.Press(keyboard.rightCtrlKey);
            InputSystem.Update();
            Assert.That(players[0].ReadInput().Handbrake, Is.False);
            Assert.That(players[1].ReadInput().Handbrake, Is.True);
        }

        [Test]
        public void A_gamepad_belongs_to_one_Player_only()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            players = PlayerDevices.ShareOut(Actions(), playerCount: 2);

            devices.Set(gamepad.rightTrigger, 1f);
            devices.Press(keyboard.aKey);
            InputSystem.Update();

            Assert.That(players[0].ReadInput().Throttle, Is.EqualTo(1f));
            Assert.That(players[0].ReadInput().Steer, Is.EqualTo(0f));
            Assert.That(players[1].ReadInput().Throttle, Is.EqualTo(0f));
            Assert.That(players[1].ReadInput().Steer, Is.EqualTo(-1f));
        }

        [Test]
        public void No_more_Players_than_devices_allow()
        {
            players = PlayerDevices.ShareOut(Actions(), playerCount: 4);

            Assert.That(players.Length, Is.EqualTo(2), "one keyboard serves two Players");
        }

        static InputActionAsset Actions() =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
    }
}
