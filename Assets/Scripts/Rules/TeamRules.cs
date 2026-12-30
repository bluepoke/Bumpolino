namespace Bumpolino.Rules
{
    /// <summary>How the Vehicles in Autoball can be shared out to the two Teams.</summary>
    public static class TeamRules
    {
        /// <summary>With more of them there is no way through to the Ball.</summary>
        public const int MostInTeam = 3;

        /// <summary>In both Teams together.</summary>
        public const int MostVehicles = 2 * MostInTeam;
    }
}
