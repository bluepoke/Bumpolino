namespace Bumpolino.Rules
{
    /// <summary>
    /// How a Vehicle and another one, or an Obstacle, ran into each other. Each speed is measured towards the
    /// other, in m/s, and is negative for one that was moving away.
    /// </summary>
    public readonly struct Impact
    {
        public readonly float OwnSpeed;
        public readonly float OthersSpeed;

        /// <summary>The other's share of the weight of both. 1 for something that nothing can move.</summary>
        public readonly float OthersShareOfWeight;

        public Impact(float ownSpeed, float othersSpeed, float othersShareOfWeight = 0.5f)
        {
            OwnSpeed = ownSpeed;
            OthersSpeed = othersSpeed;
            OthersShareOfWeight = othersShareOfWeight;
        }

        public float Strength => OwnSpeed + OthersSpeed;

        /// <summary>m/s by which it changes the speed of the Vehicle. The heavier of the two gets less of it.</summary>
        public float Jolt => Strength * OthersShareOfWeight;
    }
}
