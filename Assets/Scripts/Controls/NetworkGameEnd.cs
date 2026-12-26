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
        CannotOpen
    }
}
