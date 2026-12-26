using System;
using System.Net;
using System.Net.Sockets;

namespace Bumpolino.Networking
{
    /// <summary>Sends to PCs on the LAN and listens to them without ever waiting.</summary>
    sealed class LanSocket : IDisposable
    {
        const int MostPerLook = 32;
        const int LongestMessage = 512;

        readonly Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
        readonly byte[] buffer = new byte[LongestMessage];

        /// <param name="port">Shared with others on this PC. 0 for any that is free.</param>
        public LanSocket(int port)
        {
            if (port != 0) socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
        }

        public void Dispose() => socket.Dispose();

        /// <summary>Whoever can't be reached is left out.</summary>
        public void Send(byte[] message, EndPoint to)
        {
            try { socket.SendTo(message, to); }
            catch (SocketException) { }
        }

        /// <summary>Hands over everything that has arrived since the last time.</summary>
        public void Receive(Action<byte[], IPEndPoint> handle)
        {
            for (var i = 0; i < MostPerLook; i++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    if (socket.Available == 0) return;
                    var length = socket.ReceiveFrom(buffer, ref from);
                    var message = new byte[length];
                    Array.Copy(buffer, message, length);
                    handle(message, (IPEndPoint)from);
                }
                // Too long to be one of ours, or Windows tells that nobody was there to hear an earlier message.
                catch (SocketException) { }
            }
        }
    }
}
