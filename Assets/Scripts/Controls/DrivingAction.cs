namespace Bumpolino.Controls
{
    /// <summary>What a Player can do with their Vehicle.</summary>
    public enum DrivingAction
    {
        Steer,
        Accelerate,

        /// <summary>Also drives backwards.</summary>
        Brake,

        /// <summary>To drift.</summary>
        Handbrake,

        UsePowerUp
    }
}
