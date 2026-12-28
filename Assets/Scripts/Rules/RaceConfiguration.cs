using System;

namespace Bumpolino.Rules
{
    /// <summary>What is settled before a Race starts.</summary>
    public readonly struct RaceConfiguration
    {
        /// <summary>So many laps that nobody ever gets to the last one.</summary>
        public const int Endless = 1_000_000;

        /// <summary>As long as nobody chooses anything else. The tank in an endless Race is made for as many.</summary>
        public const int UsualLaps = 5;

        const float ShareOfRacePerTank = 0.6f;

        /// <summary>Detours that a Vehicle can afford between the start, its only stop and the finish.</summary>
        const float LapsInReserve = 0.2f;

        public readonly int Laps;

        /// <summary>How many there are on the Track. The first one is the start and finish line.</summary>
        public readonly int Checkpoints;

        /// <summary>Whether Vehicles use up fuel and have to refuel.</summary>
        public readonly bool HasRefuelling;

        /// <summary>How far a full tank lasts.</summary>
        public readonly float MetresPerTank;

        /// <summary>Without refuelling.</summary>
        public RaceConfiguration(int laps, int checkpoints) : this(laps, checkpoints, 0f, false)
        {
        }

        public RaceConfiguration(int laps, int checkpoints, float metresPerLap, bool hasRefuelling)
        {
            Laps = laps;
            Checkpoints = checkpoints;
            HasRefuelling = hasRefuelling;
            var lapsWithTank = laps == Endless ? UsualLaps : laps;
            // Vehicles pass the Pit Lane once per lap, so the longer half of an odd number of laps has to fit.
            MetresPerTank = Math.Max(ShareOfRacePerTank * lapsWithTank, (lapsWithTank + 1) / 2 + LapsInReserve) * metresPerLap;
        }
    }
}
