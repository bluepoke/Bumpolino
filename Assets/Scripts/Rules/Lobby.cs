using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>
    /// Where the Players of all PCs come together before a Race. The Host decides who gets in and who gets which
    /// Player Marker: whoever asks first.
    /// </summary>
    public sealed class Lobby
    {
        public const int MostPlayers = 8;
        public const int MostPlayersPerPC = 4;

        readonly List<(int pc, LobbyPlayer[] players)> pcs = new List<(int, LobbyPlayer[])>();

        // Also those where nobody plays for the moment.
        readonly List<int> connected = new List<int>();

        /// <summary>
        /// The PC that sets the options and starts the Races: the one that came in first, or whoever came after it as long as
        /// nobody plays there. 0 if nobody is here.
        /// </summary>
        public int Leader => connected.FirstOrDefault(pc => pcs.Any(other => other.pc == pc)) is var pc && pc > 0 ? pc : connected.FirstOrDefault();

        /// <summary>The one of these that came in first. The usual one if none of them is here.</summary>
        public int LeaderAmong(ICollection<int> some) => connected.FirstOrDefault(some.Contains) is var pc && pc > 0 ? pc : Leader;

        /// <summary>PC by PC in the order in which they came in.</summary>
        public IReadOnlyList<LobbyPlayer> Players => pcs.SelectMany(pc => pc.players).ToArray();

        /// <summary>Those where nobody is choosing any more.</summary>
        public IEnumerable<int> ReadyPCs => pcs.Where(pc => pc.players.All(player => player.IsReady)).Select(pc => pc.pc);

        /// <summary>
        /// Lets the Players of a PC in, or takes note of what they have changed. Those who want a Player Marker that is
        /// taken get the next free one.
        /// </summary>
        /// <param name="wishes">All Players of this PC. If some join later, only as many come in as there is room for.</param>
        /// <returns>False if the PC stays outside, because there is no room for all of them.</returns>
        public bool TrySettle(int pc, params LobbyPlayer[] wishes)
        {
            var place = pcs.FindIndex(other => other.pc == pc);
            var others = pcs.Where(other => other.pc != pc).SelectMany(other => other.players).Select(player => player.Marker).ToArray();
            var room = System.Math.Min(MostPlayersPerPC, MostPlayers - others.Length);
            if (wishes.Length == 0 || place < 0 && wishes.Length > room) return false;

            var taken = new HashSet<int>(others);
            var settled = wishes.Take(room).ToArray();
            for (var i = 0; i < settled.Length; i++)
            {
                settled[i].PC = pc;
                settled[i].Name = PlayerName.Clean(settled[i].Name);
                settled[i].Marker = NextFree(settled[i].Marker, taken);
                taken.Add(settled[i].Marker);
            }
            if (!connected.Contains(pc)) connected.Add(pc);
            if (place < 0) pcs.Add((pc, settled));
            else pcs[place] = (pc, settled);
            return true;
        }

        /// <summary>Nobody plays there for the moment. It keeps its turn to lead the Lobby.</summary>
        public void Leave(int pc) => pcs.RemoveAll(other => other.pc == pc);

        /// <summary>It is gone for good.</summary>
        public void Disconnect(int pc)
        {
            Leave(pc);
            connected.Remove(pc);
        }

        /// <summary>There are as many Player Markers as places, so there always is one.</summary>
        static int NextFree(int marker, ICollection<int> taken)
        {
            marker = (marker % MostPlayers + MostPlayers) % MostPlayers;
            while (taken.Contains(marker)) marker = (marker + 1) % MostPlayers;
            return marker;
        }
    }
}
