using Bumpolino.Controls;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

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
        public void Every_Player_has_a_button_for_the_Power_Up()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            players = PlayerDevices.ShareOut(Actions(), playerCount: 3);
            var buttons = new ButtonControl[] { gamepad.buttonSouth, keyboard.eKey, keyboard.enterKey };
            for (var i = 0; i < buttons.Length; i++)
            {
                devices.Press(buttons[i]);
                InputSystem.Update();
                for (var player = 0; player < players.Length; player++)
                    Assert.That(players[player].ReadInput().UsePowerUp, Is.EqualTo(player == i), $"Player {player + 1} with {buttons[i].name}");
                devices.Release(buttons[i]);
                InputSystem.Update();
            }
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
