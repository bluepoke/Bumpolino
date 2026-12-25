using System;

namespace Bumpolino.Rules
{
    /// <summary>What is the same for all Vehicles in a Race. Small enough to be copied and compared every step.</summary>
    public struct RaceClock
    {
        /// <summary>From the last Player who joins to the first red light.</summary>
        internal const float SecondsToJoin = 5f;

        /// <summary>One comes on every second. The green light follows a second after the last one.</summary>
        public const int Lights = 3;

        /// <summary>From the winner to the end of the Race.</summary>
        internal const float SecondsToFinish = 30f;

        public RacePhase Phase;

        /// <summary>Since the current phase began.</summary>
        public float SecondsInPhase;

        /// <summary>Whether the lights have turned green and the Race is not over yet.</summary>
        public bool IsRunning => Phase == RacePhase.Underway || Phase == RacePhase.LastChance;

        /// <summary>How many red lights are on.</summary>
        public int RedLights => Phase == RacePhase.Lights ? Math.Min((int)SecondsInPhase + 1, Lights) : 0;

        /// <summary>Until the red lights begin or the last chance to finish is over.</summary>
        public float SecondsLeft => Phase switch
        {
            RacePhase.Gathering => SecondsToJoin - SecondsInPhase,
            RacePhase.LastChance => SecondsToFinish - SecondsInPhase,
            _ => 0f
        };

        /// <summary>To or from the green light. Null if that is long ago or can't be foreseen yet.</summary>
        internal float? SecondsAroundGreen => Phase switch
        {
            RacePhase.Lights => Lights - SecondsInPhase,
            RacePhase.Underway => SecondsInPhase,
            _ => null
        };
    }
}
