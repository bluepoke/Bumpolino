namespace Bumpolino.Rules
{
    /// <summary>What has to be remembered about the Bumps of a Vehicle from step to step.</summary>
    public struct BumpState
    {
        /// <summary>How often the Vehicle was Bumped. Only ever grows.</summary>
        public int BumpsTaken;

        /// <summary>For so long, further impacts still belong to the last Bump.</summary>
        public float SecondsLeftOfBump;
    }
}
