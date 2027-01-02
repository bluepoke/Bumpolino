using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Those of a real gamepad. Nothing happens while it is unplugged.</summary>
    public sealed class GamepadMotors : IRumbleMotors
    {
        readonly Gamepad gamepad;

        public GamepadMotors(Gamepad gamepad) => this.gamepad = gamepad;

        public void Set(float strength)
        {
            if (gamepad.added) gamepad.SetMotorSpeeds(strength, strength);
        }
    }
}
