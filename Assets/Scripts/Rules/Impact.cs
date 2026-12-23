namespace Bumpolino.Rules
{
    /// <summary>
    /// How a Vehicle and another one ran into each other. Each speed is measured towards the other Vehicle, in
    /// m/s, and is negative for one that was moving away.
    /// </summary>
    public readonly struct Impact
    {
        public readonly float OwnSpeed;
        public readonly float OthersSpeed;

        public Impact(float ownSpeed, float othersSpeed)
        {
            OwnSpeed = ownSpeed;
            OthersSpeed = othersSpeed;
        }

        public float Strength => OwnSpeed + OthersSpeed;
    }
}
