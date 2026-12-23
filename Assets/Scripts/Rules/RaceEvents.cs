using System;

namespace Bumpolino.Rules
{
    /// <summary>What one simulation step has changed in the Race.</summary>
    [Flags]
    public enum RaceEvents
    {
        None = 0,
        LapStarted = 1,
        CheckpointMissed = 2,
        BackOnTrack = 4,
        Finished = 8,

        /// <summary>The Vehicle has to be placed at its last Checkpoint.</summary>
        Reset = 16
    }
}
