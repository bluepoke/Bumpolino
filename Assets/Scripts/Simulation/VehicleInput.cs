namespace Bumpolino.Simulation
{
    /// <summary>
    /// Everything that controls a Vehicle during one simulation step.
    /// Players, Bots, tests and the network all drive through this.
    /// </summary>
    public struct VehicleInput
    {
        /// <summary>-1 (brake, then reverse) to 1 (accelerate).</summary>
        public float Throttle;

        /// <summary>-1 (left) to 1 (right), as seen by the Driver.</summary>
        public float Steer;

        /// <summary>Locks the rear wheels: slows down and lets the tail step out.</summary>
        public bool Handbrake;

        /// <summary>Whether the button for the Power-Up is held.</summary>
        public bool UsePowerUp;
    }
}
