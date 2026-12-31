using System.Collections.Generic;

namespace Bumpolino.Rules
{
    /// <summary>What the kinds of contests need.</summary>
    public static class ContestRules
    {
        /// <summary>Why a contest can't be started. Null if it can.</summary>
        /// <param name="players">The Teams of all Players, which only matter in Autoball.</param>
        /// <param name="hasBots">Whether Bots fill it up.</param>
        public static StartProblem? ProblemWith(ContestKind contest, IReadOnlyCollection<Team> players, bool hasBots) => contest switch
        {
            ContestKind.Autoball => TeamRules.ProblemWith(players, hasBots),
            ContestKind.Knockout when !hasBots && players.Count < KnockoutRules.FewestVehicles => StartProblem.TooFewVehicles,
            _ => null
        };
    }
}
