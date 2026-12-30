using System;

namespace Bumpolino.Rules
{
    /// <summary>How far a Vehicle has got in a Race. Small enough to be copied and compared every step.</summary>
    public struct RaceProgress
    {
        const float LowFuel = 0.25f;

        /// <summary>Counts those passed in the right order, over all laps. A single one left out in between counts as well.</summary>
        public int CheckpointsPassed;

        /// <summary>How many of the last passed Checkpoints lie ahead again, because the Vehicle has turned around or starts behind them.</summary>
        public int CheckpointsGoneBack;

        /// <summary>The Vehicle has left out at least two Checkpoints in a row and has to go back.</summary>
        public bool HasMissedCheckpoint;

        /// <summary>Counted from 1. 0 as long as the Vehicle has not finished.</summary>
        public int FinishPosition;

        public bool HasFinished => FinishPosition > 0;

        /// <summary>Only in a Knockout. How many were still in when it went out, itself included, and so its position. 0 as long as it is in.</summary>
        public int OutAtPosition;

        /// <summary>Seconds since the green light. Means nothing as long as it is in.</summary>
        public float WentOutAt;

        /// <summary>Whether it was thrown out of a Knockout.</summary>
        public bool IsOut => OutAtPosition > 0;

        /// <summary>Whether the moment for a Start Boost is gone. The first attempt counts.</summary>
        public bool HasTriedStartBoost;

        /// <summary>How long the Start Boost lasts from now on.</summary>
        public float SecondsLeftOfStartBoost;

        /// <summary>For how long the Vehicle has been unable to drive on. Pauses between its attempts do not count.</summary>
        public float SecondsHelpless;

        /// <summary>The share of the tank that is empty. 0 at the start.</summary>
        public float FuelUsed;

        /// <summary>The share of the tank that is full.</summary>
        public float Fuel => 1f - FuelUsed;

        /// <summary>Whether it is time to refuel. Does not matter any more after the finish.</summary>
        public bool IsLowOnFuel => !HasFinished && Fuel < LowFuel;

        /// <summary>Whether the tank is empty. Does not matter any more after the finish.</summary>
        public bool IsLimping => !HasFinished && FuelUsed >= 1f;

        /// <summary>The Checkpoint that a Reset leads to. Leaves out those that lie ahead again.</summary>
        public int LastCheckpoint(RaceConfiguration configuration) => NextCheckpoint(configuration, CheckpointsGoneBack + 1);

        /// <summary>
        /// The one after the next. Must not be missed, because at most one in a row may be left out. Whoever has left out
        /// more has to go back to it.
        /// </summary>
        public int DueCheckpoint(RaceConfiguration configuration) => NextCheckpoint(configuration, -1);

        /// <summary>The Checkpoint that counts next, or did so that many Checkpoints ago.</summary>
        public int NextCheckpoint(RaceConfiguration configuration, int ago = 0)
        {
            var place = (CheckpointsPassed - ago) % configuration.Checkpoints;
            return place < 0 ? place + configuration.Checkpoints : place;
        }

        /// <summary>The lap being driven, from 1 to the number of laps. Also 1 before the start line.</summary>
        public int LapOf(RaceConfiguration configuration) =>
            Math.Clamp((CheckpointsPassed - 1) / configuration.Checkpoints + 1, 1, configuration.Laps);
    }
}
