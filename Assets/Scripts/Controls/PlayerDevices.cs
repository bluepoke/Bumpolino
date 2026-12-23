using System;
using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Bumpolino.Controls
{
    /// <summary>The gamepad or keyboard, or the part of it, that one Player drives with.</summary>
    public sealed class PlayerDevices : IVehicleControls, IDisposable
    {
        const float TriggerDeadZone = 0.1f;
        const string KeyboardLeft = "Keyboard Left";
        const string KeyboardRight = "Keyboard Right";

        readonly InputActionAsset actions;
        readonly InputAction steer;
        readonly InputAction throttle;
        readonly InputAction brake;
        readonly InputAction handbrake;

        /// <summary>For a Player who is alone at their PC and can use every device.</summary>
        public PlayerDevices(InputActionAsset actions) : this(actions, null, null) { }

        PlayerDevices(InputActionAsset actions, InputDevice onlyDevice, string onlyBindings)
        {
            this.actions = Object.Instantiate(actions);
            if (onlyDevice != null) this.actions.devices = new[] { onlyDevice };
            if (onlyBindings != null) this.actions.bindingMask = InputBinding.MaskByGroup(onlyBindings);
            var driving = this.actions.FindActionMap("Driving", throwIfNotFound: true);
            steer = driving.FindAction("Steer", throwIfNotFound: true);
            throttle = driving.FindAction("Throttle", throwIfNotFound: true);
            brake = driving.FindAction("Brake", throwIfNotFound: true);
            handbrake = driving.FindAction("Handbrake", throwIfNotFound: true);
            this.actions.Enable();
        }

        /// <summary>
        /// Gives each Player on this PC their own device: gamepads first, then the keyboard, which two
        /// Players can share. Returns fewer Players when there are not enough devices.
        /// </summary>
        public static PlayerDevices[] ShareOut(InputActionAsset actions, int playerCount)
        {
            if (playerCount == 1) return new[] { new PlayerDevices(actions) };

            var players = new List<PlayerDevices>();
            foreach (var gamepad in Gamepad.all)
                if (players.Count < playerCount) players.Add(new PlayerDevices(actions, gamepad, null));

            var keyboard = Keyboard.current;
            var withoutDevice = playerCount - players.Count;
            if (keyboard != null && withoutDevice == 1) players.Add(new PlayerDevices(actions, keyboard, null));
            if (keyboard != null && withoutDevice > 1)
            {
                players.Add(new PlayerDevices(actions, keyboard, KeyboardLeft));
                players.Add(new PlayerDevices(actions, keyboard, KeyboardRight));
            }
            return players.ToArray();
        }

        public VehicleInput ReadInput()
        {
            var braking = brake.ReadValue<float>();
            return new VehicleInput
            {
                Steer = steer.ReadValue<float>(),
                Throttle = braking > TriggerDeadZone ? -braking : throttle.ReadValue<float>(),
                Handbrake = handbrake.IsPressed()
            };
        }

        public void Dispose()
        {
            actions.Disable();
            Object.Destroy(actions);
        }
    }
}
