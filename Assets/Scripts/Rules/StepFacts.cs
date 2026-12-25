namespace Bumpolino.Rules
{
    /// <summary>What has happened to a Vehicle during one simulation step.</summary>
    public struct StepFacts
    {
        /// <summary>Counted from 0, the start and finish line. Null if it passed none.</summary>
        public int? PassedCheckpoint;

        /// <summary>Whether it passed the Checkpoint against the direction of the Race.</summary>
        public bool Backwards;

        public Mobility Mobility;

        /// <summary>Whether the Player tries to drive forwards, even if the Vehicle is not allowed to yet.</summary>
        public bool Accelerates;

        /// <summary>In any direction.</summary>
        public float MetresDriven;

        public bool IsInRefuellingBay;

        /// <summary>How many Vehicles have finished so far. Matters when this one does.</summary>
        public int AlreadyFinished;
    }
}
