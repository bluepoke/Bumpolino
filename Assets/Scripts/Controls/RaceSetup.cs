using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bumpolino.Controls
{
    /// <summary>What the menu hands over to the Track, and how to get from one to the other.</summary>
    public sealed class RaceSetup
    {
        /// <summary>The name of its scene.</summary>
        public const string Menu = "Menu";

        public readonly IReadOnlyList<PlayerChoice> Players;
        public readonly GameOptions Options;

        /// <summary>Whether it is a network game, which lets in the Players of all PCs.</summary>
        public readonly bool IsShared;

        public RaceSetup(IReadOnlyList<PlayerChoice> players, GameOptions options, bool isShared = false)
        {
            Players = players;
            Options = options;
            IsShared = isShared;
        }

        /// <summary>Of the Race that runs or has just ended. Null before the first one.</summary>
        public static RaceSetup Current { get; set; }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Current = null;

        public void StartRace()
        {
            Current = this;
            SceneManager.LoadScene(Options.Track);
        }

        public static void RaceAgain() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

        public static void GoToMenu() => SceneManager.LoadScene(Menu);
    }
}
