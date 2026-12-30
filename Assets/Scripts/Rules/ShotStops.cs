using System.Collections.Generic;

namespace Bumpolino.Rules
{
    /// <summary>
    /// Notices in Autoball when somebody stops a shot in front of their own Goal: the Ball was on its way there, they touch it,
    /// and a moment later it no longer is.
    /// </summary>
    public sealed class ShotStops
    {
        const float SecondsToTell = 0.3f;

        Team? wasAhead;
        int? last;
        (int vehicle, Team team, float secondsLeft)? stopping;

        /// <summary>Looks at one step.</summary>
        /// <param name="goalAhead">The Team whose Goal the Ball is on its way to now. Null if to none.</param>
        /// <param name="touches">Who has touched it since the last step, and for whom they play.</param>
        /// <param name="seconds">How long the step lasted.</param>
        /// <returns>Whoever has stopped a shot. Null most of the time.</returns>
        public int? Step(Team? goalAhead, IReadOnlyList<(int vehicle, Team team)> touches, float seconds)
        {
            foreach (var (vehicle, team) in touches)
            {
                // Whoever has shot it there themselves only gets it back.
                if (stopping == null && team == wasAhead && vehicle != last) stopping = (vehicle, team, SecondsToTell);
                last = vehicle;
            }
            wasAhead = goalAhead;
            if (stopping is not { } now) return null;
            now.secondsLeft -= seconds;
            stopping = now;
            if (now.secondsLeft > 0f) return null;
            stopping = null;
            return goalAhead == now.team ? null : now.vehicle;
        }

        /// <summary>It was a Goal after all, or the Ball lies somewhere else now.</summary>
        public void Forget() => (wasAhead, last, stopping) = (null, null, null);
    }
}
