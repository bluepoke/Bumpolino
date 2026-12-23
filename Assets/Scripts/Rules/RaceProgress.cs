using System;

namespace Bumpolino.Rules
{
    /// <summary>How far a Vehicle has got in a Race. Small enough to be copied and compared every step.</summary>
    public struct RaceProgress
    {
        /// <summary>Counts only those passed in the right order, over all laps.</summary>
        public int CheckpointsPassed;

        /// <summary>The Vehicle has skipped a part of the Track and has to go back.</summary>
        public bool HasMissedCheckpoint;

        public bool HasFinished;

        /// <summary>The lap being driven, from 1 to the number of laps. Also 1 before the start line.</summary>
        public int LapOf(RaceConfiguration race) =>
            Math.Clamp((CheckpointsPassed - 1) / race.Checkpoints + 1, 1, race.Laps);
    }
}
