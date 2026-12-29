using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Finds out which keys and buttons a Player drives with.</summary>
    public static class DrivingButtons
    {
        const string Gamepad = "Gamepad";

        /// <summary>The ways to drive, each as a group of bindings: the halves of the keyboard and the gamepad.</summary>
        public static IReadOnlyList<string> Groups { get; } = new[] { DeviceShare.KeyboardLeft, DeviceShare.KeyboardRight, Gamepad };

        /// <returns>What they are called in the Input System, without the device, such as "space" or "leftStick/x".</returns>
        public static string[] For(InputActionAsset actions, DrivingAction action, string group)
        {
            var driving = actions.FindActionMap("Driving", throwIfNotFound: true);
            return (action switch
            {
                DrivingAction.Steer => Bindings("Steer"),
                DrivingAction.Accelerate => Bindings("Throttle").Where(binding => !IsBackwards(binding)),
                // The keyboard has one axis for both.
                DrivingAction.Brake => Bindings("Throttle").Where(IsBackwards).Concat(Bindings("Brake")),
                DrivingAction.Handbrake => Bindings("Handbrake"),
                DrivingAction.UsePowerUp => Bindings("Use Power-Up"),
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            }).Select(binding => binding.effectivePath.Split('/', 2)[1]).ToArray();

            IEnumerable<InputBinding> Bindings(string name) => driving.FindAction(name, throwIfNotFound: true).bindings
                .Where(binding => !binding.isComposite && binding.groups.Split(InputBinding.Separator).Contains(group));
        }

        /// <returns>What opens the Pause Menu, called as in the Input System.</returns>
        public static string ToPause(string group) => group == Gamepad ? "start" : "escape";

        static bool IsBackwards(InputBinding binding) => binding.isPartOfComposite && binding.name.Equals("negative", StringComparison.OrdinalIgnoreCase);
    }
}
