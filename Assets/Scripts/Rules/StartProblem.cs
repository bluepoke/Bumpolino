namespace Bumpolino.Rules
{
    /// <summary>Why a contest can't be started with the Players as they are.</summary>
    public enum StartProblem
    {
        /// <summary>In Autoball. More than both Teams together have room for.</summary>
        TooManyPlayers,

        /// <summary>In Autoball. Somebody has to change to the other one.</summary>
        TooManyInTeam,

        /// <summary>In Autoball. There are no Bots who could fill it.</summary>
        EmptyTeam,

        /// <summary>In a Knockout. Nobody else is there who could be out, not even Bots.</summary>
        TooFewVehicles
    }
}
