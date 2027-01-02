namespace Bumpolino.Controls
{
    /// <summary>What lets a gamepad rumble.</summary>
    public interface IRumbleMotors
    {
        /// <param name="strength">From 0, which is still, to 1. Stays so until it is set again.</param>
        void Set(float strength);
    }
}
