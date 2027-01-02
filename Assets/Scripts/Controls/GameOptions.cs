using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>What was set in the menu. This PC remembers it.</summary>
    [Serializable]
    public sealed class GameOptions
    {
        public const int MostLaps = 9;
        public const int LoudestVolume = 10;

        const string EndOfIdKey = " of this PC";
        const string EndOfCodeKey = " to come back";

        [SerializeField] bool isCup;
        [SerializeField] ContestKind contest;
        // Only in what version 2 has saved, which knew no other kinds of contest.
        [SerializeField] bool isDerby;
        [SerializeField] string track = "";
        [SerializeField] string arena = "";
        [SerializeField] WeatherChoice weather = WeatherChoice.Sun;
        [SerializeField] int laps = RaceConfiguration.UsualLaps;
        [SerializeField] bool hasBots = true;
        // Named as in the options that are already saved.
        [SerializeField] BotChoice botLevel = BotChoice.Medium;
        [SerializeField] bool hasRefuelling = true;
        [SerializeField] PlayedOn playedOn;
        [SerializeField] int musicVolume = 8;
        [SerializeField] int soundVolume = LoudestVolume;
        [SerializeField] string language = "";
        [SerializeField] int screenWidth;
        [SerializeField] int screenHeight;
        [SerializeField] GraphicsQuality graphicsQuality;
        [SerializeField] bool hasSplitScreen;
        [SerializeField] bool areHalvesSwapped;
        [SerializeField] bool hasChaseView;
        [SerializeField] bool hasScreenShake = true;
        [SerializeField] bool hasRumble = true;
        [SerializeField] bool hasHighlights = true;
        [SerializeField] List<Remembered> choices = new List<Remembered>();
        [SerializeField] List<Remembered> named = new List<Remembered>();

        /// <summary>Under which name they are kept. Tests have one of their own.</summary>
        public static string Key { get; set; } = "Options";

        /// <summary>The name of the scene of Autoball, which takes place nowhere else.</summary>
        public const string Stadium = "Stadium";

        /// <summary>Whether there is a Race on every Track, or a Derby in every Arena, instead of a single one. Never where there is no Cup.</summary>
        public bool IsCup { get => isCup && HasCup(contest); set => isCup = value; }

        /// <summary>Whether there is a Cup for a way to play.</summary>
        public static bool HasCup(ContestKind contest) => contest is ContestKind.Race or ContestKind.Derby;

        /// <summary>The name of its scene. Empty if none was ever chosen.</summary>
        public string Track { get => track; set => track = value; }

        /// <summary>The way to play. It also decides whether the Track or the Arena counts.</summary>
        public ContestKind Contest { get => contest; set => contest = value; }

        /// <summary>The name of its scene. Empty if none was ever chosen.</summary>
        public string Arena { get => arena; set => arena = value; }

        /// <summary>The Track or the Arena, whichever of them counts now.</summary>
        public string Venue => contest switch
        {
            ContestKind.Derby => arena,
            ContestKind.Autoball => Stadium,
            _ => track
        };

        public WeatherChoice Weather { get => weather; set => weather = value; }

        /// <summary>From 1 to the most. Goes on at the other end.</summary>
        public int Laps { get => laps; set => laps = (value - 1 + MostLaps) % MostLaps + 1; }

        /// <summary>Null if there are no Bots.</summary>
        public BotChoice? Bots
        {
            get => hasBots ? botLevel : (BotChoice?)null;
            set => (hasBots, botLevel) = (value != null, value ?? botLevel);
        }

        /// <summary>Lets Bots in again, as strong as they were the last time.</summary>
        public void LetBotsIn() => hasBots = true;

        /// <summary>Where this PC goes on after the choice of the Players.</summary>
        public PlayedOn PlayedOn { get => playedOn; set => playedOn = value; }

        public bool HasRefuelling { get => hasRefuelling; set => hasRefuelling = value; }

        /// <summary>From 0, which is silent, to the loudest. Goes on at the other end.</summary>
        public int MusicVolume { get => musicVolume; set => musicVolume = WrapVolume(value); }

        /// <summary>That of everything but the music. From 0, which is silent, to the loudest. Goes on at the other end.</summary>
        public int SoundVolume { get => soundVolume; set => soundVolume = WrapVolume(value); }

        static int WrapVolume(int value) => (value + LoudestVolume + 1) % (LoudestVolume + 1);

        /// <summary>Empty as long as nobody has chosen one.</summary>
        public string Language { get => language; set => language = value; }

        /// <summary>Null for that of the screen, whichever one it is.</summary>
        public ScreenSize? Resolution
        {
            get => screenHeight > 0 ? new ScreenSize(screenWidth, screenHeight) : (ScreenSize?)null;
            set => (screenWidth, screenHeight) = (value?.Width ?? 0, value?.Height ?? 0);
        }

        public GraphicsQuality GraphicsQuality { get => graphicsQuality; set => graphicsQuality = value; }

        /// <summary>Whether two Players on this PC get a Half of the screen each. Means nothing for any other number of them.</summary>
        public bool HasSplitScreen { get => hasSplitScreen; set => hasSplitScreen = value; }

        /// <summary>Whether the one who has joined first gets the right Half instead of the left one.</summary>
        public bool AreHalvesSwapped { get => areHalvesSwapped; set => areHalvesSwapped = value; }

        /// <summary>Whether the only Player on this PC sees a Race or a Knockout in the Chase View. Means nothing for several of them.</summary>
        public bool HasChaseView { get => hasChaseView; set => hasChaseView = value; }

        /// <summary>Whether the screen shakes at a Crash of a Player on this PC.</summary>
        public bool HasScreenShake { get => hasScreenShake; set => hasScreenShake = value; }

        /// <summary>Whether gamepads rumble at a Crash or a hard hit of the Player who holds them.</summary>
        public bool HasRumble { get => hasRumble; set => hasRumble = value; }

        /// <summary>Whether this PC shows the Highlights after a contest.</summary>
        public bool HasHighlights { get => hasHighlights; set => hasHighlights = value; }

        /// <summary>Tells this PC apart from others, even after it was switched off. It is random and says nothing else about it.</summary>
        public static string IdOfPC
        {
            get
            {
                var key = Key + EndOfIdKey;
                if (!PlayerPrefs.HasKey(key))
                {
                    PlayerPrefs.SetString(key, Guid.NewGuid().ToString("N"));
                    PlayerPrefs.Save();
                }
                return PlayerPrefs.GetString(key);
            }
        }

        /// <summary>The Join Code that was right for this game. Empty if there was none.</summary>
        public static string JoinCodeFor(string gameId)
        {
            var known = PlayerPrefs.GetString(Key + EndOfCodeKey, "").Split(' ');
            return known.Length == 2 && known[0] == gameId ? known[1] : "";
        }

        /// <summary>Only that of the last game, so that whoever loses the connection gets back into it.</summary>
        public static void RememberJoinCode(string gameId, string code)
        {
            PlayerPrefs.SetString(Key + EndOfCodeKey, $"{gameId} {code}");
            PlayerPrefs.Save();
        }

        /// <summary>As if the game had never been started on this PC.</summary>
        public static void Forget()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey(Key + EndOfIdKey);
            PlayerPrefs.DeleteKey(Key + EndOfCodeKey);
        }

        public static GameOptions Load()
        {
            var options = JsonUtility.FromJson<GameOptions>(PlayerPrefs.GetString(Key, "{}"));
            if (options.isDerby) (options.contest, options.isDerby) = (ContestKind.Derby, false);
            return options;
        }

        /// <summary>Takes over what the Race will be like, but nothing that is up to each PC.</summary>
        public void SetRaceLike(GameOptions other)
        {
            // Also if it does not count just now.
            isCup = other.isCup;
            Contest = other.Contest;
            Track = other.Track;
            Arena = other.Arena;
            Weather = other.Weather;
            Laps = other.Laps;
            Bots = other.Bots;
            HasRefuelling = other.HasRefuelling;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        /// <summary>What the Player who joined at this place chose the last time.</summary>
        /// <returns>The name of the Vehicle Model and the number of the Player Marker.</returns>
        internal (string model, int marker) ChoiceOf(int place) =>
            place < choices.Count ? (choices[place].model, choices[place].marker) : ("", place);

        public void Remember(IReadOnlyList<PlayerChoice> players)
        {
            // Those of more Players than there are today stay.
            choices = players.Select(player => Describe(player, "")).Concat(choices.Skip(players.Count)).ToList();
            foreach (var player in players.Reverse().Where(player => player.Name != "")) Remember(player);
        }

        /// <summary>All Player Names that were entered on this PC, the last used first.</summary>
        public IEnumerable<string> Names => named.Select(player => player.name);

        /// <summary>What a Player of this name chose the last time.</summary>
        /// <returns>The name of the Vehicle Model and the number of the Player Marker. Null if there was none.</returns>
        internal (string model, int marker)? ChoiceOf(string name) =>
            named.Where(player => PlayerName.AreSame(player.name, name)).Select(player => ((string, int)?)(player.model, player.marker)).FirstOrDefault();

        /// <summary>Puts a Player who has a name at the beginning of the list.</summary>
        internal void Remember(PlayerChoice player)
        {
            RemoveName(player.Name);
            named.Insert(0, Describe(player, player.Name));
        }

        /// <summary>Puts a known name at the beginning of the list, in the way it is written now. What was chosen with it stays.</summary>
        internal void UseAgain(string name)
        {
            var known = named.First(player => PlayerName.AreSame(player.name, name));
            RemoveName(name);
            known.name = name;
            named.Insert(0, known);
        }

        internal void ForgetName(string name)
        {
            RemoveName(name);
            Save();
        }

        void RemoveName(string name) => named.RemoveAll(player => PlayerName.AreSame(player.name, name));

        static Remembered Describe(PlayerChoice player, string name) => new Remembered { name = name, model = player.Model.name, marker = player.Marker };

        [Serializable]
        struct Remembered
        {
            // Empty except in the list of names.
            public string name;
            public string model;
            public int marker;
        }
    }
}
