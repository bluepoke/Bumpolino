namespace Bumpolino.Networking
{
    /// <summary>Why a network game is over for a PC that did not leave it.</summary>
    public enum NetworkGameEnd
    {
        ConnectionLost,
        HostNotFound,
        NoRoom,
        DifferentVersion
    }
}
