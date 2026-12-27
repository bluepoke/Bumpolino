using Bumpolino.Rules;

namespace Bumpolino.Controls
{
    /// <summary>A network game that somebody has opened on the LAN or on the Server.</summary>
    public readonly struct OpenGame
    {
        /// <summary>On the LAN that of the Host.</summary>
        public readonly string Name;

        public readonly string Address;
        public readonly ushort Port;

        /// <summary>How many there are on all PCs. Bots make room for others.</summary>
        public readonly int Players;

        public readonly bool IsRaceRunning;

        /// <summary>Tells it apart from an older one at the same place. Empty on the LAN.</summary>
        public readonly string Id;

        public bool IsOnServer => Id != "";

        /// <summary>Whether it takes a Join Code to get in.</summary>
        public readonly bool IsProtected;

        public OpenGame(string name, string address, ushort port, int players, bool isRaceRunning, string id = "", bool isProtected = false)
        {
            Name = name;
            Address = address;
            Port = port;
            Players = players;
            IsRaceRunning = isRaceRunning;
            Id = id;
            IsProtected = isProtected;
        }

        /// <summary>However many Players it has by now.</summary>
        public bool IsSameAs(OpenGame other) => Address == other.Address && Port == other.Port && Id == other.Id;

        public bool HasRoomFor(int players) => Players + players <= Lobby.MostPlayers;
    }
}
