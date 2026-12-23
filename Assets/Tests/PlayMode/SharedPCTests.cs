using Bumpolino.Controls;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace Bumpolino.Tests
{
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
