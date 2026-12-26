using Bumpolino.Controls;
using Unity.Netcode;

namespace Bumpolino.Networking
{
    static class Disconnection
    {
        /// <summary>What it means for a PC that is not the Host.</summary>
        /// <param name="wasAdmitted">Whether the Host had let its Players in.</param>
        public static NetworkGameEnd Explain(NetworkStreamDisconnectReason reason, bool wasAdmitted) => reason switch
        {
            NetworkStreamDisconnectReason.MaxConnectionAttempts => NetworkGameEnd.HostNotFound,
            NetworkStreamDisconnectReason.BadProtocolVersion => NetworkGameEnd.DifferentVersion,
            // The Host only turns away a PC whose Players don't fit in.
            NetworkStreamDisconnectReason.ClosedByRemote when !wasAdmitted => NetworkGameEnd.NoRoom,
            NetworkStreamDisconnectReason.ClosedByRemote => NetworkGameEnd.HostLeft,
            _ => NetworkGameEnd.ConnectionLost
        };
    }
}
