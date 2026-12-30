namespace Bumpolino.Rules
{
    /// <summary>A Player in the lobby of a network game and what they have chosen.</summary>
    public struct LobbyPlayer
    {
        /// <summary>The number of the PC they sit at.</summary>
        public int PC;

        /// <summary>The number of their Vehicle Model.</summary>
        public int Model;

        /// <summary>The number of their Player Marker, from 0.</summary>
        public int Marker;

        /// <summary>For which they play Autoball. Null as long as they have no wish, and never once the Lobby has settled it.</summary>
        public Team? Team;

        public bool IsReady;

        /// <summary>Their Player Name. Empty or null if they have none.</summary>
        public string Name;
    }
}
