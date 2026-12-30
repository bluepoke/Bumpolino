namespace Bumpolino.Rules
{
    /// <summary>Why Autoball can't be started with the Players as they are.</summary>
    public enum TeamProblem
    {
        /// <summary>More than both Teams together have room for.</summary>
        TooManyPlayers,

        /// <summary>Somebody has to change to the other one.</summary>
        TooManyInTeam,

        /// <summary>There are no Bots who could fill it.</summary>
        EmptyTeam
    }
}
