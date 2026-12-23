using System;

namespace Bumpolino.Rules
{
    /// <summary>How far a Vehicle has got in a Race. Small enough to be copied and compared every step.</summary>
    public struct RaceProgress
    {
        /// <summary>Counts only those passed in the right order, over all laps.</summary>
        public int CheckpointsPassed;

        /// <summary>How many of the last passed Checkpoints lie ahead again, because the Vehicle has turned around.</summary>
        public int CheckpointsGoneBack;

        /// <summary>The Vehicle has skipped a part of the Track and has to go back.</summary>
        public bool HasMissedCheckpoint;

        public bool HasFinished;

        /// <summary>For how long the Vehicle has been unable to drive on.</summary>
        public float SecondsHelpless;

        /// <summary>The Checkpoint that a Reset leads to. It never lies ahead of a Vehicle that has turned around.</summary>
        public int LastCheckpoint(RaceConfiguration configuration) => CheckpointBefore(configuration, CheckpointsGoneBack + 1);

        /// <summary>Which Checkpoint is next, or was passed that many before it.</summary>
        internal int CheckpointBefore(RaceConfiguration configuration, int back)
        {
            var place = (CheckpointsPassed - back) % configuration.Checkpoints;
            return place < 0 ? place + configuration.Checkpoints : place;
        }

        /// <summary>The lap being driven, from 1 to the number of laps. Also 1 before the start line.</summary>
        public int LapOf(RaceConfiguration configuration) =>
            Math.Clamp((CheckpointsPassed - 1) / configuration.Checkpoints + 1, 1, configuration.Laps);
    }
}
