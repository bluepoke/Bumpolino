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

        // The names of the scenes. The rink has a roof, which is left out of the picture.
        static readonly string[] Roofed = { "BumperCarRink" };
        static readonly Weather[] WithoutRain = WeatherRules.All.Where(weather => weather != Weather.Rain).ToArray();

        public readonly IReadOnlyList<PlayerChoice> Players;
        public readonly GameOptions Options;

        /// <summary>Whether it is a network game, which lets in the Players of all PCs.</summary>
        public readonly bool IsShared;

        /// <summary>Null in a single Race, in a Knockout, and on a PC that is not the Host.</summary>
        public readonly Cup Cup;

        /// <summary>Null in a single Race.</summary>
        public readonly CupStage? Stage;

        /// <summary>That of this Race or Derby. Drawn once, also if it is started again.</summary>
        public readonly Weather Weather;

        /// <summary>Whether only Bots race, and endlessly, to be watched.</summary>
        public bool IsForShow { get; private set; }

        public RaceSetup(IReadOnlyList<PlayerChoice> players, GameOptions options, Cup cup = null) : this(players, options, false, cup, cup?.Stage, DrawWeather(options, cup))
        {
        }

        RaceSetup(IReadOnlyList<PlayerChoice> players, GameOptions options, bool isShared, Cup cup, CupStage? stage, Weather weather)
        {
            Cup = cup;
            Stage = stage;
            Players = players;
            Options = options;
            IsShared = isShared;
            Weather = weather;
        }

        /// <summary>Of a network game.</summary>
        /// <param name="cup">Only the Host has it.</param>
        /// <param name="weather">What the Host or the Server has drawn.</param>
        public static RaceSetup Shared(IReadOnlyList<PlayerChoice> players, GameOptions options, Cup cup, CupStage? stage, Weather weather) =>
            new RaceSetup(players, options, true, cup, stage, weather);

        /// <summary>Without anybody who plays. It has nothing to do with what is set on this PC.</summary>
        public static RaceSetup ForShow(string track) => new RaceSetup(new PlayerChoice[0], new GameOptions { Track = track }) { IsForShow = true };

        /// <summary>The Weather of the next Race or Derby. In a network game only the Host or the Server draws it, for all PCs.</summary>
        /// <param name="cup">The one that the Race belongs to, or null if it is a single one.</param>
        public static Weather DrawWeather(GameOptions options, Cup cup) =>
            WeatherRules.Draw(options.Weather, WeatherOn(cup?.Venue ?? options.Venue), Random.Range(0, int.MaxValue));

        /// <summary>The kinds of Weather that there are on a Track or in an Arena.</summary>
        static IReadOnlyList<Weather> WeatherOn(string venue) => Roofed.Contains(venue) ? WithoutRain : WeatherRules.All;

        /// <summary>A Cup on these Tracks or in these Arenas if that is what was set, or else null.</summary>
        public static Cup NewCup(GameOptions options, IReadOnlyList<string> tracks, IReadOnlyList<string> arenas) => options.StartsCup ? NewCup(options.Contest == ContestKind.Derby ? arenas : tracks) : null;

        static Cup NewCup(IReadOnlyList<string> venues) => new Cup(venues, Random.Range(0, int.MaxValue));

        /// <summary>Of the Race that runs or has just ended. Null before the first one.</summary>
        public static RaceSetup Current { get; set; }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Current = null;

        public void StartRace()
        {
            Current = this;
            SceneManager.LoadScene(Cup?.Venue ?? Options.Venue);
        }

        /// <summary>Goes on with the Cup, or else starts the same again.</summary>
        /// <param name="race">The one that is over.</param>
        public static void RaceOn(Contest race)
        {
            if (CountRace(race) is { } cup) new RaceSetup(Current.Players, Current.Options, cup).StartRace();
            else
            {
                if (Current != null) Current = new RaceSetup(Current.Players, Current.Options);
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        /// <summary>Gives the points for a Race that is over and notes what counts for the Awards. To be called only once for each.</summary>
        /// <returns>The Cup to go on with, which is a new one after the last Race. Null in a single Race.</returns>
        public static Cup CountRace(Contest race)
        {
            if (Current?.Cup is not { } cup) return null;
            cup.CountRace(race.Standings.Select(race.RacerOf).ToArray(), race.Standings.Select(race.CountsOf).ToArray());
            return cup.IsOver ? NewCup(cup.Venues) : cup;
        }

        public static void GoToMenu() => SceneManager.LoadScene(Menu);
    }
}
