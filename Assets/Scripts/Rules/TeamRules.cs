using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>How the Vehicles in Autoball can be shared out to the two Teams.</summary>
    public static class TeamRules
    {
        /// <summary>With more of them there is no way through to the Ball.</summary>
        public const int MostInTeam = 2;

        /// <summary>In both Teams together.</summary>
        public const int MostVehicles = 2 * MostInTeam;

        public static Team Other(Team team) => team == Team.Stripes ? Team.Dots : Team.Stripes;

        /// <summary>The one that the next one joins who has no wish.</summary>
        /// <param name="teams">Those of everybody who is there already.</param>
        public static Team Smaller(IEnumerable<Team> teams) => teams.Sum(team => team == Team.Stripes ? 1 : -1) > 0 ? Team.Dots : Team.Stripes;

        /// <summary>Null if nothing is wrong.</summary>
        /// <param name="players">The Teams of all Players.</param>
        /// <param name="hasBots">Whether Bots fill up both of them.</param>
        public static StartProblem? ProblemWith(IReadOnlyCollection<Team> players, bool hasBots)
        {
            var stripes = players.Count(team => team == Team.Stripes);
            var dots = players.Count - stripes;
            if (players.Count > MostVehicles) return StartProblem.TooManyPlayers;
            if (stripes > MostInTeam || dots > MostInTeam) return StartProblem.TooManyInTeam;
            return !hasBots && (stripes == 0 || dots == 0) ? StartProblem.EmptyTeam : null;
        }
    }
}
