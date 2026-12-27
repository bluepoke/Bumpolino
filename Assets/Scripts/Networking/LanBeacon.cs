using System;
using System.Net.Sockets;
using Bumpolino.Controls;

namespace Bumpolino.Networking
{
    /// <summary>Lets the PCs on the LAN know about the game of this Host.</summary>
    public sealed class LanBeacon : IDisposable
    {
        /// <summary>Where Hosts are asked. Tests, several of which may run at the same time, use another one.</summary>
        public static int Port { get; set; } = 7978;

        readonly int id = Guid.NewGuid().GetHashCode();
        readonly LanSocket socket;

        LanBeacon(LanSocket socket) => this.socket = socket;

        /// <returns>Null if something else keeps others from asking here.</returns>
        public static LanBeacon TryOpen()
        {
            try { return new LanBeacon(new LanSocket(Port)); }
            catch (SocketException) { return null; }
        }

        public void Dispose() => socket.Dispose();

        /// <summary>Answers everybody who has asked since the last time.</summary>
        public void Answer(OpenGame game) => socket.Receive((message, from) =>
        {
            if (LanAnnouncement.IsQuestion(message)) socket.Send(LanAnnouncement.Answer(id, game), from);
        });
    }
}
