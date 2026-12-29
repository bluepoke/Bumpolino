namespace Bumpolino.Rules
{
    /// <summary>What a Vehicle has achieved in a Derby. Small enough to be copied and compared every step.</summary>
    public struct DerbyScore
    {
        public int Points;

        public int CrashesCaused;

        /// <summary>When it got its last point, in seconds since the green light.</summary>
        public float ReachedAt;
    }
}
