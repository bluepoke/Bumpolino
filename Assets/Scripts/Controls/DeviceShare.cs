using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Bumpolino.Controls
{
    /// <summary>What one Player needs to drive: a gamepad, the keyboard or one half of it.</summary>
    public readonly struct DeviceShare
    {
        const string KeyboardLeft = "Keyboard Left";
        const string KeyboardRight = "Keyboard Right";

        /// <summary>Names the join buttons for the screen.</summary>
        public const string HowToJoin = "Join: Space (WASD), Enter (arrows) or gamepad A";

        public readonly InputDevice Device;

        /// <summary>The group of bindings that belong to it, or null for all of the device.</summary>
        public readonly string Bindings;

        public DeviceShare(InputDevice device, string bindings = null)
        {
            Device = device;
            Bindings = bindings;
        }

        /// <summary>All that are connected, gamepads first.</summary>
        public static IEnumerable<DeviceShare> Connected()
        {
            var gamepads = Gamepad.all.Select(gamepad => new DeviceShare(gamepad));
            return Keyboard.current is { } keyboard ? gamepads.Concat(HalvesOf(keyboard)) : gamepads;
        }

        public static DeviceShare[] HalvesOf(Keyboard keyboard) =>
            new[] { new DeviceShare(keyboard, KeyboardLeft), new DeviceShare(keyboard, KeyboardRight) };

        /// <summary>Whether its button for joining was pressed in this frame.</summary>
        public bool AsksToJoin() => JoinButtons().Any(button => button.wasPressedThisFrame);

        IEnumerable<ButtonControl> JoinButtons() => Device switch
        {
            Gamepad gamepad => new[] { gamepad.buttonSouth, gamepad.startButton },
            Keyboard keyboard when Bindings == KeyboardLeft => new[] { keyboard.spaceKey },
            Keyboard keyboard => new[] { keyboard.enterKey, keyboard.numpadEnterKey },
            _ => new ButtonControl[0]
        };
    }
}
