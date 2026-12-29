using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Bumpolino.Controls
{
    /// <summary>What one Player needs to drive: a gamepad, the keyboard or one half of it.</summary>
    public readonly struct DeviceShare
    {
        internal const string KeyboardLeft = "Keyboard Left";
        internal const string KeyboardRight = "Keyboard Right";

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

        public bool IsGamepad => Device is Gamepad;

        public bool IsLeftHalfOfKeyboard => Device is Keyboard && Bindings == KeyboardLeft;

        public bool IsHeld(MenuButton button) => ButtonsFor(button).Any(control => control.isPressed && IsMeant(control));

        public bool Pressed(MenuButton button) => ButtonsFor(button).Any(control => control.wasPressedThisFrame && IsMeant(control));

        /// <summary>A stick that is pushed at an angle only means the direction in which it is pushed further.</summary>
        static bool IsMeant(ButtonControl control)
        {
            if (control.parent is not StickControl stick) return true;
            var push = stick.ReadValue();
            var isUpOrDown = control == stick.up || control == stick.down;
            return isUpOrDown == Mathf.Abs(push.y) > Mathf.Abs(push.x);
        }

        IEnumerable<ButtonControl> ButtonsFor(MenuButton button) => Device switch
        {
            Gamepad gamepad => button switch
            {
                MenuButton.Up => new[] { gamepad.dpad.up, gamepad.leftStick.up },
                MenuButton.Down => new[] { gamepad.dpad.down, gamepad.leftStick.down },
                MenuButton.Left => new[] { gamepad.dpad.left, gamepad.leftStick.left },
                MenuButton.Right => new[] { gamepad.dpad.right, gamepad.leftStick.right },
                MenuButton.Confirm => new[] { gamepad.buttonSouth, gamepad.startButton },
                MenuButton.Name => new[] { gamepad.buttonNorth },
                MenuButton.Pause => new[] { gamepad.startButton },
                _ => new[] { gamepad.buttonEast }
            },
            Keyboard keyboard when Bindings == KeyboardLeft => new[] { button switch
            {
                MenuButton.Up => keyboard.wKey,
                MenuButton.Down => keyboard.sKey,
                MenuButton.Left => keyboard.aKey,
                MenuButton.Right => keyboard.dKey,
                MenuButton.Confirm => keyboard.spaceKey,
                MenuButton.Name => keyboard.qKey,
                _ => keyboard.escapeKey
            } },
            Keyboard keyboard => button switch
            {
                MenuButton.Up => new[] { keyboard.upArrowKey },
                MenuButton.Down => new[] { keyboard.downArrowKey },
                MenuButton.Left => new[] { keyboard.leftArrowKey },
                MenuButton.Right => new[] { keyboard.rightArrowKey },
                MenuButton.Confirm => new[] { keyboard.enterKey, keyboard.numpadEnterKey },
                MenuButton.Name => new[] { keyboard.rightShiftKey },
                // The same as on the left half.
                MenuButton.Pause => new[] { keyboard.escapeKey },
                _ => new[] { keyboard.backspaceKey }
            },
            _ => new ButtonControl[0]
        };
    }
}
