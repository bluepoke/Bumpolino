using Bumpolino.Rules;

namespace Bumpolino.Controls
{
    /// <summary>A network game that somebody has opened on the LAN.</summary>
    public readonly struct LanGame
    {
        /// <summary>That of the Host.</summary>
        public readonly string Name;

        public readonly string Address;
        public readonly ushort Port;

        /// <summary>How many there are on all PCs. Bots make room for others.</summary>
        public readonly int Players;

        public readonly bool IsRaceRunning;

        public LanGame(string name, string address, ushort port, int players, bool isRaceRunning)
        {
            Name = name;
            Address = address;
            Port = port;
            Players = players;
            IsRaceRunning = isRaceRunning;
        }

        /// <summary>However many Players it has by now.</summary>
        public bool IsSameAs(LanGame other) => Address == other.Address && Port == other.Port;

        public bool HasRoomFor(int players) => Players + players <= Lobby.MostPlayers;
    }
}
