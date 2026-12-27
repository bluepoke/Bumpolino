namespace Bumpolino.Controls
{
    /// <summary>Why a network game is over, or never began, for a PC that did not leave it.</summary>
    public enum NetworkGameEnd
    {
        ConnectionLost,
        HostLeft,
        HostNotFound,
        NoRoom,
        DifferentVersion,

        /// <summary>This PC can't be a Host, because something else uses all of its ports.</summary>
        CannotOpen,

        /// <summary>The service with the list of games does not answer.</summary>
        ServerNotFound,

        /// <summary>The one that was in the list is gone, or can't be reached.</summary>
        GameNotFound,

        /// <summary>To a game on the Server.</summary>
        ServerLost,

        /// <summary>One on the Server.</summary>
        GameEnded,
        WrongJoinCode,

        /// <summary>So many wrong Join Codes were tried that the Server didn't get to this one.</summary>
        TooManyMistakes,
        NameTaken,

        /// <summary>It has no room for another game.</summary>
        ServerFull,

        /// <summary>There are enough from this address already.</summary>
        TooManyGames,

        /// <summary>The Server has failed to start it.</summary>
        CannotCreate
    }
}
