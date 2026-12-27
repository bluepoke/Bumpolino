using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Bumpolino.Controls;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Finds the games on the LAN by asking all PCs again and again. Asks in every network that this PC is in, because
    /// without a way to the internet Windows doesn't know which one is meant.
    /// </summary>
    sealed class LanSearch : IDisposable
    {
        const float SecondsBetweenQuestions = 1f;

        // Several questions or answers may get lost.
        const float SecondsToForget = 3.5f;

        readonly LanSocket socket = new LanSocket(0);
        readonly List<(int id, OpenGame game, float heardAt)> found = new List<(int, OpenGame, float)>();
        float askedAt = float.NegativeInfinity;

        /// <summary>In the order in which they were found, so that the list doesn't jump.</summary>
        public IReadOnlyList<OpenGame> Games { get; private set; } = new OpenGame[0];

        public void Dispose() => socket.Dispose();

        /// <param name="now">s</param>
        public void Update(float now)
        {
            if (now - askedAt >= SecondsBetweenQuestions)
            {
                askedAt = now;
                foreach (var address in EverybodyAround()) socket.Send(LanAnnouncement.Question, new IPEndPoint(address, LanBeacon.Port));
            }
            socket.Receive((message, from) =>
            {
                if (LanAnnouncement.TryRead(message, from.Address.ToString(), out var id, out var game)) Remember(id, game, now);
            });
            found.RemoveAll(other => now - other.heardAt > SecondsToForget);
            Games = found.Select(other => other.game).ToArray();
        }

        void Remember(int id, OpenGame game, float now)
        {
            var place = found.FindIndex(other => other.id == id);
            if (place < 0) found.Add((id, game, now));
            else if (found[place].game.Address == game.Address) found[place] = (id, game, now);
            // The same one at another address. The first one stays, because it has answered the fastest.
        }

        static IEnumerable<IPAddress> EverybodyAround()
        {
            // Another instance on this PC, also without any network.
            yield return IPAddress.Loopback;
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up || network.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var own in network.GetIPProperties().UnicastAddresses)
                    if (own.Address.AddressFamily == AddressFamily.InterNetwork && own.IPv4Mask is { } mask) yield return BroadcastAddress(own.Address, mask);
            }
        }

        static IPAddress BroadcastAddress(IPAddress own, IPAddress mask) =>
            new IPAddress(own.GetAddressBytes().Zip(mask.GetAddressBytes(), (part, fixedPart) => (byte)(part | ~fixedPart)).ToArray());
    }
}
