namespace Bumpolino.Rules
{
    /// <summary>What has happened to a Vehicle during one simulation step.</summary>
    public struct StepFacts
    {
        /// <summary>Counted from 0, the start and finish line. Null if it passed none.</summary>
        public int? PassedCheckpoint;

        /// <summary>Whether it passed the Checkpoint against the direction of the Race.</summary>
        public bool Backwards;

        /// <summary>Whether it has fallen, lies on its roof or is stuck.</summary>
        public bool IsHelpless;
    }
}
