namespace Bumpolino.Simulation
{
    /// <summary>A small Obstacle that Vehicles push away. It stays where it lands.</summary>
    public sealed class LooseObstacle : Obstacle
    {
        /// <summary>On one Track. All of them are simulated again whenever a prediction is corrected (see ADR 0001).</summary>
        public const int Most = 25;
    }
}
