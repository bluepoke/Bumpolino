using System;

namespace Bumpolino.Rules
{
    /// <summary>What is the same for all Vehicles in a Race or a Derby. Small enough to be copied and compared every step.</summary>
    public struct RaceClock
    {
        /// <summary>From the last Vehicle that enters to the first red light. Enough to find the own one.</summary>
        internal const float SecondsToGetReady = 3f;

        const int Lights = 3;
        const float SecondsPerLight = 1f;

        /// <summary>From the first red light to the green one, which follows the last red one as they follow each other.</summary>
        internal const float SecondsOfLights = Lights * SecondsPerLight;

        /// <summary>From the winner to the end of the Race.</summary>
        internal const float SecondsToFinish = 30f;

        public RacePhase Phase;

        /// <summary>Since the current phase began.</summary>
        public float SecondsInPhase;

        /// <summary>Whether the lights have turned green and the Race is not over yet.</summary>
        public bool IsRunning => Phase == RacePhase.Underway || Phase == RacePhase.LastChance;

        /// <summary>How many red lights are on.</summary>
        public int RedLights => Phase == RacePhase.Lights ? Math.Min((int)(SecondsInPhase / SecondsPerLight) + 1, Lights) : 0;

        /// <summary>Until the red lights begin or the last chance to finish is over.</summary>
        public float SecondsLeft => Phase switch
        {
            RacePhase.Gathering => SecondsToGetReady - SecondsInPhase,
            RacePhase.LastChance => SecondsToFinish - SecondsInPhase,
            _ => 0f
        };

        /// <summary>To or from the green light. Null before the lights begin and after the winner has finished.</summary>
        internal float? SecondsAroundGreen => Phase switch
        {
            RacePhase.Lights => SecondsOfLights - SecondsInPhase,
            RacePhase.Underway => SecondsInPhase,
            _ => null
        };
    }
}
