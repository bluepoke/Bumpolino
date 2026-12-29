using System;

namespace Bumpolino.Rules
{
    /// <summary>Decides how a Derby begins and ends. Repeatable like the other race rules.</summary>
    public static class DerbyRules
    {
        /// <summary>From the green light to the end.</summary>
        public const float SecondsOfDerby = 180f;

        /// <summary>Begins like a Race, but ends for everybody at once.</summary>
        public static RaceClock StepClock(RaceClock clock, RaceFacts facts, float seconds)
        {
            // Nobody finishes earlier than the others.
            facts.Finished = 0;
            var isOver = clock.Phase == RacePhase.Underway && clock.SecondsInPhase >= SecondsOfDerby;
            return isOver ? new RaceClock { Phase = RacePhase.Over } : RaceRules.StepClock(clock, facts, seconds);
        }

        /// <summary>All of them until the light turns green.</summary>
        public static float SecondsLeft(RaceClock clock) => clock.Phase switch
        {
            RacePhase.Underway => Math.Max(0f, SecondsOfDerby - clock.SecondsInPhase),
            RacePhase.Over => 0f,
            _ => SecondsOfDerby
        };
    }
}
