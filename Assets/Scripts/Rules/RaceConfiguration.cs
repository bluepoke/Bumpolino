namespace Bumpolino.Rules
{
    /// <summary>What is settled before a Race starts.</summary>
    public readonly struct RaceConfiguration
    {
        /// <summary>Less than 1 and more than a half, so that one stop is needed and enough.</summary>
        const float ShareOfRacePerTank = 0.6f;

        public readonly int Laps;

        /// <summary>How many there are on the Track. The first one is the start and finish line.</summary>
        public readonly int Checkpoints;

        /// <summary>Whether Vehicles use up fuel and have to refuel.</summary>
        public readonly bool HasRefuelling;

        /// <summary>How far a full tank lasts.</summary>
        internal readonly float MetresPerTank;

        public RaceConfiguration(int laps, int checkpoints, float metresPerLap = 0f, bool hasRefuelling = false)
        {
            Laps = laps;
            Checkpoints = checkpoints;
            HasRefuelling = hasRefuelling;
            MetresPerTank = ShareOfRacePerTank * laps * metresPerLap;
        }
    }
}
