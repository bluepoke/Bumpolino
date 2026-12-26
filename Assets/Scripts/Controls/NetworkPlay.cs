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

        /// <summary>True until the Host has let this PC in or turned it away.</summary>
        public abstract bool IsJoining { get; }

        /// <summary>The Host has let this PC in, or it is the Host. Also true during the Race.</summary>
        public abstract bool IsInLobby { get; }

        public abstract bool IsHost { get; }

        /// <summary>Whether there is a Race now in which nobody on this PC takes part, so that they wait for the next one.</summary>
        public abstract bool IsMissingRace { get; }

        /// <summary>On the way to the Track or back. Until it is there nobody can change or start anything.</summary>
        public abstract bool IsTravelling { get; }

        /// <summary>Those on all PCs.</summary>
        public abstract IReadOnlyList<LobbyPlayer> Players { get; }

        public abstract bool AreAllReady { get; }

        /// <summary>What the Host has set. Whoever is not the Host can't change it.</summary>
        public abstract GameOptions Options { get; }

        /// <summary>Why the last network game has ended. Null if this PC has left it.</summary>
        public abstract NetworkGameEnd? LastEnd { get; }

        /// <summary>The games on the LAN, as long as somebody looks for them.</summary>
        public abstract IReadOnlyList<LanGame> LanGames { get; }

        /// <summary>To be called in every frame in which somebody looks at the list.</summary>
        public abstract void LookForLanGames();

        /// <summary>Makes this PC the Host.</summary>
        /// <param name="options">What is changed in them later counts as well.</param>
        /// <returns>False if that is not possible.</returns>
        public abstract bool Open(PlayerChoices choices, GameOptions options);

        public abstract void Join(LanGame game);

        public abstract void Leave();

        /// <summary>To be called in every frame in the menu. Tells the others what has been chosen here, and settles who gets which Player Marker.</summary>
        public abstract void Share(PlayerChoices choices);

        /// <summary>Takes everybody who is ready to the Track, also those who have waited for the last Race to end. Only for the Host.</summary>
        /// <param name="cup">The one that the Race belongs to, or null if it is a single one.</param>
        public abstract void StartRace(Cup cup);

        /// <summary>Takes everybody back to the menu. Only for the Host.</summary>
        public abstract void EndRace();
    }
}
