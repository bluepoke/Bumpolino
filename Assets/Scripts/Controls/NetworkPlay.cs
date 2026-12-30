using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Racing together with other PCs, as far as the menu and the displays have to know about it.</summary>
    public abstract class NetworkPlay : MonoBehaviour
    {
        /// <summary>Stays from the menu to the Track and back. Null if the game was not started in the menu.</summary>
        public static NetworkPlay Current { get; protected set; }

        /// <summary>The network game that this PC takes part in, or null.</summary>
        public static NetworkPlay Together => Current && Current.IsInLobby ? Current : null;

        /// <summary>True until the Host or the Server has let this PC in or turned it away.</summary>
        public abstract bool IsJoining { get; }

        /// <summary>This PC was let in, or it is the Host. Also true during the Race.</summary>
        public abstract bool IsInLobby { get; }

        /// <summary>
        /// Whether this PC sets the options and starts the Races. On the LAN that is the Host, and on the Server whoever has
        /// come first of those who are there, or of those in the Race while there is one.
        /// </summary>
        public abstract bool IsLeader { get; }

        /// <summary>The first Player on the PC that does so, and their number. Null if nobody plays there for the moment.</summary>
        public abstract (int number, string name)? Leader { get; }

        /// <summary>Whether the game goes on without this PC, whoever it is.</summary>
        public abstract bool IsOnServer { get; }

        /// <summary>Of a game on the Server.</summary>
        public abstract string GameName { get; }

        /// <summary>That others need to get into this game. Empty if it takes none.</summary>
        public abstract string JoinCode { get; }

        /// <summary>The names of their scenes, in the order of a Cup.</summary>
        public IReadOnlyList<string> Tracks { get; set; } = new string[0];

        /// <summary>The names of their scenes, in the order of a Cup made of Derbies.</summary>
        public IReadOnlyList<string> Arenas { get; set; } = new string[0];

        /// <summary>Whether there is a Race now in which nobody on this PC takes part, so that they wait for the next one.</summary>
        public abstract bool IsMissingRace { get; }

        /// <summary>On the way to the Track or back. Until it is there nobody can change or start anything.</summary>
        public abstract bool IsTravelling { get; }

        /// <summary>Those on all PCs.</summary>
        public abstract IReadOnlyList<LobbyPlayer> Players { get; }

        public abstract bool AreAllReady { get; }

        /// <summary>What the Race will be like. What the Leader changes in them counts for everybody.</summary>
        public abstract GameOptions Options { get; }

        /// <summary>Why the last network game has ended. Null if this PC has left it.</summary>
        public abstract NetworkGameEnd? LastEnd { get; }

        /// <summary>The games on the LAN, as long as somebody looks for them.</summary>
        public abstract IReadOnlyList<OpenGame> LanGames { get; }

        /// <summary>To be called in every frame in which somebody looks at the list.</summary>
        public abstract void LookForLanGames();

        /// <summary>The games on the Server, as long as somebody looks for them. Null as long as it has not answered.</summary>
        public abstract IReadOnlyList<OpenGame> ServerGames { get; }

        /// <summary>Why there is no list of them. Null if there is one, or if it is still on the way.</summary>
        public abstract NetworkGameEnd? ServerProblem { get; }

        /// <summary>To be called in every frame in which somebody looks at the list.</summary>
        public abstract void LookForServerGames();

        /// <summary>Starts a game on the Server and joins it.</summary>
        /// <param name="joinCode">Empty if everybody can join.</param>
        /// <param name="options">What is changed in them later counts as well.</param>
        public abstract void Create(string name, string joinCode, GameOptions options);

        /// <summary>Makes this PC the Host.</summary>
        /// <param name="options">What is changed in them later counts as well.</param>
        /// <returns>False if that is not possible.</returns>
        public abstract bool Open(PlayerChoices choices, GameOptions options);

        /// <param name="joinCode">Only on the Server. The one that was right the last time if it is empty.</param>
        public abstract void Join(OpenGame game, string joinCode = "");

        public abstract void Leave();

        /// <summary>To be called in every frame in the menu. Tells the others what has been chosen here, and settles who gets which Player Marker.</summary>
        public abstract void Share(PlayerChoices choices);

        /// <summary>Takes everybody who is ready to the Track, also those who have waited for the last Race to end. Only for the Leader.</summary>
        /// <param name="cup">The one that the Race belongs to, or null if it is a single one. The Server has its own.</param>
        public abstract void StartRace(Cup cup);

        /// <summary>Takes everybody back to the menu. Only for the Leader.</summary>
        public abstract void EndRace();
    }
}
