using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bumpolino.Controls
{
    /// <summary>What the menu hands over to the Track, and how to get from one to the other.</summary>
    public sealed class RaceSetup
    {
        const string Menu = "Menu";

        public readonly IReadOnlyList<PlayerChoice> Players;
        public readonly GameSettings Settings;

        public RaceSetup(IReadOnlyList<PlayerChoice> players, GameSettings settings)
        {
            Players = players;
            Settings = settings;
        }

        /// <summary>Of the Race that runs or has just ended. Null before the first one.</summary>
        public static RaceSetup Current { get; set; }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Current = null;

        public void StartRace()
        {
            Current = this;
            SceneManager.LoadScene(Settings.Track);
        }

        public static void RaceAgain() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

        public static void GoToMenu() => SceneManager.LoadScene(Menu);
    }
}
