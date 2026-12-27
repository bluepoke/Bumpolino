using Bumpolino.Controls;
using Unity.Netcode;

namespace Bumpolino.Networking
{
    static class Disconnection
    {
        /// <summary>What it means for a PC that is not the Host.</summary>
        /// <param name="wasAdmitted">Whether its Players had been let in.</param>
        /// <param name="isOnServer">Whether the game has no Host.</param>
        public static NetworkGameEnd Explain(NetworkStreamDisconnectReason reason, bool wasAdmitted, bool isOnServer = false) => reason switch
        {
            NetworkStreamDisconnectReason.MaxConnectionAttempts => isOnServer ? NetworkGameEnd.GameNotFound : NetworkGameEnd.HostNotFound,
            NetworkStreamDisconnectReason.BadProtocolVersion => NetworkGameEnd.DifferentVersion,
            // The Host only turns away a PC whose Players don't fit in.
            NetworkStreamDisconnectReason.ClosedByRemote when !wasAdmitted => NetworkGameEnd.NoRoom,
            NetworkStreamDisconnectReason.ClosedByRemote => isOnServer ? NetworkGameEnd.GameEnded : NetworkGameEnd.HostLeft,
            _ => isOnServer ? NetworkGameEnd.ServerLost : NetworkGameEnd.ConnectionLost
        };
    }
}
