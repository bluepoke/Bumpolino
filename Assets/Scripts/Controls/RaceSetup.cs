using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bumpolino.Controls
{
    /// <summary>What the menu hands over to the Track, and how to get from one to the other.</summary>
    public sealed class RaceSetup
    {
        /// <summary>The name of its scene.</summary>
        public const string Menu = "Menu";

        /// <summary>The name of the scene that the game starts with.</summary>
        public const string Title = "Title";

        public readonly IReadOnlyList<PlayerChoice> Players;
        public readonly GameOptions Options;

        /// <summary>Whether it is a network game, which lets in the Players of all PCs.</summary>
        public readonly bool IsShared;

        /// <summary>Null in a single Race, and on a PC that is not the Host.</summary>
        public readonly Cup Cup;

        /// <summary>Null in a single Race.</summary>
        public readonly CupStage? Stage;

        /// <summary>Whether only Bots race, and endlessly, to be watched.</summary>
        public bool IsForShow { get; private set; }

        public RaceSetup(IReadOnlyList<PlayerChoice> players, GameOptions options, Cup cup = null) : this(players, options, false, cup, cup?.Stage)
        {
        }

        RaceSetup(IReadOnlyList<PlayerChoice> players, GameOptions options, bool isShared, Cup cup, CupStage? stage)
        {
            Cup = cup;
            Stage = stage;
            Players = players;
            Options = options;
            IsShared = isShared;
        }

        /// <summary>Of a network game.</summary>
        /// <param name="cup">Only the Host has it.</param>
        public static RaceSetup Shared(IReadOnlyList<PlayerChoice> players, GameOptions options, Cup cup, CupStage? stage) =>
            new RaceSetup(players, options, true, cup, stage);

        /// <summary>Without anybody who plays. It has nothing to do with what is set on this PC.</summary>
        public static RaceSetup ForShow(string track) => new RaceSetup(new PlayerChoice[0], new GameOptions { Track = track }) { IsForShow = true };

        /// <summary>A Cup on these Tracks if that is what was set, or else null.</summary>
        public static Cup NewCup(GameOptions options, IReadOnlyList<string> tracks) => options.IsCup ? NewCup(tracks) : null;

        static Cup NewCup(IReadOnlyList<string> tracks) => new Cup(tracks, Random.Range(0, int.MaxValue));

        /// <summary>Of the Race that runs or has just ended. Null before the first one.</summary>
        public static RaceSetup Current { get; set; }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Current = null;

        public void StartRace()
        {
            Current = this;
            SceneManager.LoadScene(Cup?.Track ?? Options.Track);
        }

        /// <summary>Goes on with the Cup, or else races on the same Track again.</summary>
        /// <param name="race">The one that is over.</param>
        public static void RaceOn(Contest race)
        {
            if (CountRace(race) is { } cup) new RaceSetup(Current.Players, Current.Options, cup).StartRace();
            else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>Gives the points for a Race that is over and notes what counts for the Awards. To be called only once for each.</summary>
        /// <returns>The Cup to go on with, which is a new one after the last Race. Null in a single Race.</returns>
        public static Cup CountRace(Contest race)
        {
            if (Current?.Cup is not { } cup) return null;
            cup.CountRace(race.Standings.Select(race.RacerOf).ToArray(), race.Standings.Select(race.CountsOf).ToArray());
            return cup.IsOver ? NewCup(cup.Tracks) : cup;
        }

        public static void GoToMenu() => SceneManager.LoadScene(Menu);
    }
}
