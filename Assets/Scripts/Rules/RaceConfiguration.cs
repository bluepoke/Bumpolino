using System;

namespace Bumpolino.Rules
{
    /// <summary>What is settled before a Race starts.</summary>
    public readonly struct RaceConfiguration
    {
        const float ShareOfRacePerTank = 0.6f;

        /// <summary>Detours that a Vehicle can afford between the start, its only stop and the finish.</summary>
        const float LapsInReserve = 0.2f;

        public readonly int Laps;

        /// <summary>How many there are on the Track. The first one is the start and finish line.</summary>
        public readonly int Checkpoints;

        /// <summary>Whether Vehicles use up fuel and have to refuel.</summary>
        public readonly bool HasRefuelling;

        /// <summary>How far a full tank lasts.</summary>
        internal readonly float MetresPerTank;

        /// <summary>Without refuelling.</summary>
        public RaceConfiguration(int laps, int checkpoints) : this(laps, checkpoints, 0f, false)
        {
        }

        public RaceConfiguration(int laps, int checkpoints, float metresPerLap, bool hasRefuelling)
        {
            Laps = laps;
            Checkpoints = checkpoints;
            HasRefuelling = hasRefuelling;
            // Vehicles pass the Pit Lane once per lap, so the longer half of an odd number of laps has to fit.
            MetresPerTank = Math.Max(ShareOfRacePerTank * laps, (laps + 1) / 2 + LapsInReserve) * metresPerLap;
        }
    }
}
