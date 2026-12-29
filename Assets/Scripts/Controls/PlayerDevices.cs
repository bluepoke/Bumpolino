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

        readonly InputActionAsset actions;
        readonly InputAction steer;
        readonly InputAction throttle;
        readonly InputAction brake;
        readonly InputAction handbrake;
        readonly InputAction usePowerUp;

        // Pressed in the Pause Menu, maybe to close it, and must not do anything else until they are released.
        readonly HashSet<InputAction> pressedInMenu = new HashSet<InputAction>();

        /// <summary>Whether nobody on this PC drives for the moment, because the Pause Menu is open.</summary>
        public static bool AreHandsOff { get; set; }

        /// <summary>For a Player who is alone at their PC and can use every device.</summary>
        public PlayerDevices(InputActionAsset actions) : this(actions, default) { }

        /// <summary>For a Player who has joined with one device, or with a part of it.</summary>
        public PlayerDevices(InputActionAsset actions, DeviceShare share)
        {
            this.actions = Object.Instantiate(actions);
            if (share.Device != null) this.actions.devices = new[] { share.Device };
            if (share.Bindings != null) this.actions.bindingMask = InputBinding.MaskByGroup(share.Bindings);
            var driving = this.actions.FindActionMap("Driving", throwIfNotFound: true);
            steer = driving.FindAction("Steer", throwIfNotFound: true);
            throttle = driving.FindAction("Throttle", throwIfNotFound: true);
            brake = driving.FindAction("Brake", throwIfNotFound: true);
            handbrake = driving.FindAction("Handbrake", throwIfNotFound: true);
            usePowerUp = driving.FindAction("Use Power-Up", throwIfNotFound: true);
            foreach (var button in new[] { handbrake, usePowerUp })
            {
                button.started += _ =>
                {
                    if (AreHandsOff) pressedInMenu.Add(button);
                };
                button.canceled += _ => pressedInMenu.Remove(button);
            }
            this.actions.Enable();
        }

        /// <summary>
        /// Gives each Player on this PC their own device: gamepads first, then the keyboard, which two
        /// Players can share. Returns fewer when there are not enough devices.
        /// </summary>
        public static PlayerDevices[] ShareOut(InputActionAsset actions, int playerCount)
        {
            if (playerCount == 1) return new[] { new PlayerDevices(actions) };

            var shares = new List<PlayerDevices>();
            foreach (var gamepad in Gamepad.all)
                if (shares.Count < playerCount) shares.Add(new PlayerDevices(actions, new DeviceShare(gamepad)));

            var keyboard = Keyboard.current;
            var withoutDevice = playerCount - shares.Count;
            if (keyboard != null && withoutDevice == 1) shares.Add(new PlayerDevices(actions, new DeviceShare(keyboard)));
            if (keyboard != null && withoutDevice > 1)
                foreach (var half in DeviceShare.HalvesOf(keyboard)) shares.Add(new PlayerDevices(actions, half));
            return shares.ToArray();
        }

        public VehicleInput ReadInput()
        {
            if (AreHandsOff) return default;
            var braking = brake.ReadValue<float>();
            return new VehicleInput
            {
                Steer = steer.ReadValue<float>(),
                Throttle = braking > TriggerDeadZone ? -braking : throttle.ReadValue<float>(),
                Handbrake = IsHeld(handbrake),
                UsePowerUp = IsHeld(usePowerUp)
            };
        }

        bool IsHeld(InputAction button) => button.IsPressed() && !pressedInMenu.Contains(button);

        public void Dispose()
        {
            actions.Disable();
            Object.Destroy(actions);
        }
    }
}
