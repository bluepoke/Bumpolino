namespace Bumpolino.Rules
{
    /// <summary>What is settled before a Race starts.</summary>
    public readonly struct RaceConfiguration
    {
        public readonly int Laps;

        /// <summary>How many there are on the Track. The first one is the start and finish line.</summary>
        public readonly int Checkpoints;

        public RaceConfiguration(int laps, int checkpoints)
        {
            Laps = laps;
            Checkpoints = checkpoints;
        }
    }
}
