using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Presses a button again and again while a Player holds it, to get through a long list.</summary>
    sealed class HeldButtons
    {
        const float SecondsToRepeat = 0.4f;
        const float SecondsBetweenRepeats = 0.08f;

        readonly DeviceShare share;
        float repeatsAt = float.PositiveInfinity;

        public HeldButtons(DeviceShare share) => this.share = share;

        public bool IsRepeated(MenuButton button)
        {
            var isPressed = share.Pressed(button);
            if (!isPressed && (!share.IsHeld(button) || Time.unscaledTime < repeatsAt)) return false;
            repeatsAt = Time.unscaledTime + (isPressed ? SecondsToRepeat : SecondsBetweenRepeats);
            return true;
        }
    }
}
