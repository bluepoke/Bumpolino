namespace Bumpolino.Rules
{
    /// <summary>What a Player has done and what has happened to them, as far as an Award can be given for it. In a Cup over all of it.</summary>
    public struct AwardCounts
    {
        public int BumpsCaused;
        public int BumpsTaken;
        public int CrashesCaused;
        public int Ejections;

        /// <summary>m/s by which the most violent Crash of their own changed the speed of the Vehicle.</summary>
        public float HardestJolt;

        public int PowerUpsUsed;
        public float SecondsLimping;
        public float SecondsInWater;
        public float SecondsBesideRoad;
        public int CheckpointsMissed;

        /// <summary>With tomatoes from a Balloon.</summary>
        public int DriversHit;

        /// <summary>In Autoball, for the own Team.</summary>
        public int Goals;

        public int OwnGoals;

        /// <summary>In front of the own Goal.</summary>
        public int ShotsStopped;
    }
}
