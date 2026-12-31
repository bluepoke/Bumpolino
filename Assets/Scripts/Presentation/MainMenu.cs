using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// The start screen. First the Players join and choose, then they set up the Race or the Derby together. There they can also open
    /// a network game for others on the LAN or on the Server, or join one, and then see who else is there.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        const int MostGamesShown = 8;

        static readonly BotChoice?[] BotChoices = { null, BotChoice.Easy, BotChoice.Medium, BotChoice.Hard, BotChoice.Mixed };

        static readonly ContestKind[] ContestKinds = { ContestKind.Race, ContestKind.Derby, ContestKind.Autoball, ContestKind.Knockout };
        static readonly WeatherChoice[] WeatherChoices = { WeatherChoice.Sun, WeatherChoice.Rain, WeatherChoice.Night, WeatherChoice.Random };

        /// <summary>Closes the game. Tests, which would end with it, put something else here.</summary>
        public static Action Quit { get; set; } = Close;

        [SerializeField] VehicleModels models;
        [SerializeField] PlayerMarkers markers;
        [SerializeField] VehicleShow show;
        [SerializeField, Tooltip("The names of the scenes")] string[] tracks;
        [SerializeField, Tooltip("The names of the scenes")] string[] arenas;
        [SerializeField, Tooltip("Lets the volume of the sounds be heard when it is changed")] AudioSource example;
        [SerializeField, Tooltip("What the help says about driving")] InputActionAsset actions;

        readonly List<PlayerCard> cards = new List<PlayerCard>();
        readonly List<MenuRow> rows = new List<MenuRow>();
        readonly List<MenuRow> gameRows = new List<MenuRow>();
        GameOptions options;
        PlayerChoices choices;
        VisualElement playerPage;
        VisualElement racePage;
        Label title;
        Label gameTitle;
        Label hint;
        Label notice;
        Label end;
        LobbyDisplay lobby;
        HelpScreen help;
        MenuRow start;
        MenuRow preferencesRow;
        MenuRow helpRow;
        MenuRow open;
        MenuRow create;
        MenuRow gameName;
        MenuRow joinCode;
        MenuRow confirmGame;
        MenuRow selected;
        OpenGame selectedGame;
        bool isSettingUpRace;
        bool isTooFull;
        Page page;

        // Of a new game on the Server.
        string newName = "";
        string newCode = "";

        // The text that somebody here is just entering, and who that is.
        TextEntry entry;
        DeviceShare writer;
        Action<string> takeText;
        bool isCodeTooShort;

        static NetworkPlay Play => NetworkPlay.Current;

        static bool IsAlone => NetworkPlay.Together == null;

        static bool IsGuest => NetworkPlay.Together is { IsLeader: false };

        /// <summary>What the Race will be like. Only the Leader decides that.</summary>
        GameOptions Settled => NetworkPlay.Together?.Options ?? options;

        /// <summary>Whether the Players here can choose to have a Half of the screen each.</summary>
        bool CanSplitScreen => ShowsOptions && choices.Players.Count == SplitScreen.Halves;

        /// <summary>Why the contest can't be started with those who are here. Null if it can.</summary>
        StartProblem? StartProblem => ContestRules.ProblemWith(Settled.Contest,
            NetworkPlay.Together is { } together ? together.Players.Select(player => player.Team ?? default).ToArray() : choices.Players.Select(player => player.Team).ToArray(), Settled.Bots != null);

        bool ShowsOptions => page == Page.Options;

        bool ShowsPreferences => page == Page.Preferences;

        bool IsLookingForGames => page is Page.LanGames or Page.ServerGames;

        /// <summary>The ones that are on the screen now.</summary>
        IReadOnlyList<OpenGame> Games => page switch
        {
            Page.LanGames => Play.LanGames,
            Page.ServerGames => Play.ServerGames ?? new OpenGame[0],
            _ => new OpenGame[0]
        };

        void Start()
        {
            options = GameOptions.Load();
            if (!tracks.Contains(options.Track)) options.Track = tracks[0];
            if (!arenas.Contains(options.Arena)) options.Arena = arenas[0];
            if (Play) (Play.Tracks, Play.Arenas) = (tracks, arenas);
            choices = new PlayerChoices(models, markers.All.Count, options, RaceSetup.Current?.Players ?? new PlayerChoice[0]);

            var root = GetComponent<UIDocument>().rootVisualElement;
            playerPage = root.Q("player-page");
            racePage = root.Q("race-page");
            title = root.Q<Label>("title");
            gameTitle = root.Q<Label>("game-title");
            hint = root.Q<Label>("hint");
            notice = root.Q<Label>("notice");
            end = root.Q<Label>("end");
            lobby = new LobbyDisplay(root.Q("lobby"), markers);
            help = new HelpScreen(root.Q("help"), actions, models);
            for (var i = 0; i < LocalPlayers.MostPlayers; i++) cards.Add(new PlayerCard(playerPage));
            AddRows();
        }

        void Update()
        {
            // What has been chosen counts now.
            if (Play && Play.IsTravelling)
            {
                // With the Player Markers that they have got in the end, in case they have to join again.
                if (isSettingUpRace) Remember();
                isSettingUpRace = false;
                return;
            }
            GameResolution.Follow(options);
            choices.LeaveOutDisconnected();
            if (isSettingUpRace) SetUpRace();
            else choices.Update();
            // On the way to the Track already, or closed.
            if (!enabled) return;
            if (Play) Play.Share(choices);
            // Whoever sets up the Race does it from the next frame on, because they have just pressed something.
            if (choices.AreAllReady && !isSettingUpRace)
            {
                selected = start;
                Remember();
            }
            isSettingUpRace = choices.AreAllReady;
            if (!isSettingUpRace || !IsAlone && page is not (Page.Help or Page.Preferences)) page = Page.Options;
            if (page != Page.NewGame && page != Page.JoinCode) StopWriting();
            if (IsLookingForGames) LookForGames();
            if (page != Page.Help && !selected.CanBeSelected) selected = FirstSelected;
            Display();
        }

        /// <summary>What is most likely wanted on a page. Of the options that is to start, or to leave if that is up to somebody else.</summary>
        MenuRow FirstSelected => page switch
        {
            Page.LanGames => open,
            Page.NewGame => confirmGame,
            Page.JoinCode => joinCode,
            Page.Preferences => rows.Find(row => row.CanBeSelected),
            _ => create.CanBeSelected ? create : start.CanBeSelected ? start : rows.Find(row => row.CanBeSelected && row.Do != null && row != preferencesRow && row != helpRow)
        };

        void Remember()
        {
            options.Remember(choices.Players);
            options.Save();
        }

        void AddRows()
        {
            var list = racePage.Q("rows");
            AddOption("contest", () => ShowsOptions, () => Texts.Get($"contest.{Settled.Contest}"), steps => Settled.Contest = Next(ContestKinds, Settled.Contest, steps));
            AddOption("cup", () => ShowsOptions && GameOptions.HasCup(Settled.Contest), () => Texts.Get(Settled.IsCup ? "menu.on" : "menu.off"), _ => Settled.IsCup = !Settled.IsCup);
            AddOption("track", () => ShowsOptions && !Settled.IsCup && Settled.Contest is ContestKind.Race or ContestKind.Knockout, () => Texts.Get($"track.{Settled.Track}"), steps => Settled.Track = Next(tracks, Settled.Track, steps));
            AddOption("arena", () => ShowsOptions && !Settled.IsCup && Settled.Contest == ContestKind.Derby, () => Texts.Get($"arena.{Settled.Arena}"), steps => Settled.Arena = Next(arenas, Settled.Arena, steps));
            AddOption("weather", () => ShowsOptions, () => Texts.Get($"weather.{Settled.Weather}"), steps => Settled.Weather = Next(WeatherChoices, Settled.Weather, steps));
            AddOption("laps", () => ShowsOptions && Settled.Contest == ContestKind.Race, () => Settled.Laps.ToString(), steps => Settled.Laps += steps);
            AddOption("bots", () => ShowsOptions, () => Texts.Get($"bots.{Settled.Bots?.ToString() ?? "none"}"), steps => Settled.Bots = Next(BotChoices, Settled.Bots, steps));
            AddOption("refuelling", () => ShowsOptions && Settled.Contest == ContestKind.Race, () => Texts.Get(Settled.HasRefuelling ? "menu.on" : "menu.off"), _ => Settled.HasRefuelling = !Settled.HasRefuelling);
            // Those are up to each PC.
            for (var i = 0; i < LocalPlayers.MostPlayers; i++)
            {
                var number = i;
                rows.Add(new MenuRow(list, () => Texts.Get("menu.team", NameOf(number)), () => ShowsOptions && Settled.Contest == ContestKind.Autoball && number < choices.Players.Count,
                    () => Texts.Get($"team.{choices.Players[number].Team}"), _ => choices.Players[number].ChangeTeam(), () => true));
            }
            AddOption("view", () => CanSplitScreen, () => Texts.Get(options.HasSplitScreen ? "menu.split-screen" : "menu.shared-zoom"), _ => options.HasSplitScreen = !options.HasSplitScreen, isShared: false);
            AddOption("halves", () => CanSplitScreen && options.HasSplitScreen, TextForHalves, _ => options.AreHalvesSwapped = !options.AreHalvesSwapped, isShared: false);
            AddOption("music", () => ShowsPreferences, () => TextForVolume(options.MusicVolume), steps => options.MusicVolume += steps, isShared: false);
            AddOption("sounds", () => ShowsPreferences, () => TextForVolume(options.SoundVolume), ChangeSoundVolume, isShared: false);
            AddOption("language", () => ShowsPreferences && IsAlone, () => Texts.Get("language"), steps => Texts.Language = options.Language = Next(Texts.Languages, Texts.Language, steps), isShared: false);
            AddOption("resolution", () => ShowsPreferences, TextForResolution, ChangeResolution, isShared: false);
            AddOption("screen-shake", () => ShowsPreferences, () => Texts.Get(options.HasScreenShake ? "menu.on" : "menu.off"), _ => options.HasScreenShake = !options.HasScreenShake, isShared: false);
            AddOption("highlights", () => ShowsPreferences, () => Texts.Get(options.HasHighlights ? "menu.on" : "menu.off"), _ => options.HasHighlights = !options.HasHighlights, isShared: false);
            rows.Add(start = new MenuRow(list, () => Texts.Get($"contest.{Settled.Contest}.start"), null, () => ShowsOptions && !IsGuest, StartRace));
            rows.Add(new MenuRow(list, "lan", () => ShowsOptions && IsAlone && Play, () => GoTo(Page.LanGames)));
            rows.Add(new MenuRow(list, "online", () => ShowsOptions && IsAlone && Play, () => GoTo(Page.ServerGames)));
            rows.Add(preferencesRow = new MenuRow(list, "preferences", () => ShowsOptions, () => page = Page.Preferences));
            rows.Add(helpRow = new MenuRow(list, "help", () => ShowsOptions, OpenHelp));
            rows.Add(new MenuRow(list, "quit", () => ShowsOptions && IsAlone, () => Quit()));
            rows.Add(new MenuRow(list, "close-game", () => ShowsOptions && !IsAlone && !IsGuest && !Play.IsOnServer, () => Play.Leave()));
            rows.Add(new MenuRow(list, "leave-game", () => ShowsOptions && IsGuest && !Play.IsOnServer, () => Play.Leave()));
            rows.Add(new MenuRow(list, "leave-online", () => ShowsOptions && NetworkPlay.Together is { IsOnServer: true }, () => Play.Leave()));

            for (var i = 0; i < MostGamesShown; i++)
            {
                var number = i;
                gameRows.Add(new MenuRow(list, () => Games[number].Name, () => TextFor(Games[number]), () => number < Games.Count, () => Join(Games[number])));
            }
            rows.AddRange(gameRows);
            rows.Add(open = new MenuRow(list, "open-game", () => page == Page.LanGames, () => Play.Open(choices, options)));
            rows.Add(create = new MenuRow(list, "create-game", () => page == Page.ServerGames && Play.ServerProblem == null, SuggestGame));
            rows.Add(gameName = new MenuRow(list, () => Texts.Get("menu.game-name"), () => TextFor(gameName, newName), () => page == Page.NewGame, WriteName));
            rows.Add(joinCode = new MenuRow(list, () => Texts.Get("menu.join-code"), () => TextFor(joinCode, page == Page.JoinCode ? "" : newCode == "" ? Texts.Get("menu.no-code") : newCode),
                () => page is Page.NewGame or Page.JoinCode, WriteCode));
            rows.Add(confirmGame = new MenuRow(list, "create", () => page == Page.NewGame, () => Play.Create(newName, newCode, options)));
            rows.Add(new MenuRow(list, "back", () => !ShowsOptions, GoBack));
            selected = start;

            void AddOption(string what, Func<bool> isOffered, Func<string> value, Action<int> change, bool isShared = true) =>
                rows.Add(new MenuRow(list, () => Texts.Get($"menu.{what}"), isOffered, value, change, () => !isShared || !IsGuest));
        }

        static string TextForVolume(int volume) => volume == 0 ? Texts.Get("menu.off") : volume.ToString();

        /// <summary>From left to right.</summary>
        string TextForHalves()
        {
            var (left, right) = options.AreHalvesSwapped ? (1, 0) : (0, 1);
            return $"{NameOf(left)} | {NameOf(right)}";
        }

        /// <summary>The same as in the lobby, which counts those on all PCs.</summary>
        /// <param name="place">Counted from 0 on this PC.</param>
        string NameOf(int place)
        {
            var inLobby = NetworkPlay.Together?.Players.ToList().FindIndex(player => player.Marker == choices.Players[place].Marker) ?? -1;
            return Texts.NameOf(choices.Players[place].Name, (inLobby < 0 ? place : inLobby) + 1);
        }

        string TextForResolution()
        {
            var now = GameResolution.Of(options);
            return GameResolution.IsOwn(now) ? Texts.Get("menu.own-resolution", now) : now.ToString();
        }

        void ChangeResolution(int steps) => GameResolution.Choose(options, Next(GameResolution.Offered, GameResolution.Of(options), steps));

        void ChangeSoundVolume(int steps)
        {
            options.SoundVolume += steps;
            example.Play();
        }

        static string TextFor(OpenGame game) => $"{game.Players}/{Lobby.MostPlayers}"
            + (!game.HasRoomFor(1) ? $", {Texts.Get("menu.full")}" : game.IsRaceRunning ? $", {Texts.Get("menu.racing")}" : "") + (game.IsProtected ? $", {Texts.Get("menu.protected")}" : "");

        void GoTo(Page next)
        {
            page = next;
            isTooFull = false;
            // Whatever went wrong before, it is something else that they want now.
            Play.Leave();
        }

        /// <summary>Only on this PC. Whatever goes on in a network game goes on.</summary>
        void OpenHelp()
        {
            page = Page.Help;
            help.GoToFirstPage();
        }

        void CloseHelp()
        {
            page = Page.Options;
            selected = helpRow;
        }

        /// <summary>As with the help, a network game goes on.</summary>
        void ClosePreferences()
        {
            page = Page.Options;
            selected = preferencesRow;
        }

        void ReadHelp()
        {
            foreach (var share in choices.Players.Select(player => player.Share))
            {
                if (share.Pressed(MenuButton.Left)) help.Turn(-1);
                if (share.Pressed(MenuButton.Right)) help.Turn(1);
                var goesOn = share.Pressed(MenuButton.Confirm);
                if (share.Pressed(MenuButton.Back) || goesOn && help.IsOnLastPage)
                {
                    CloseHelp();
                    return;
                }
                if (goesOn) help.Turn(1);
            }
        }

        /// <summary>Nobody has to think of a name.</summary>
        void SuggestGame()
        {
            var names = Texts.Get("menu.game-names").Split('|').Select(GameName.Clean).ToArray();
            var free = names.Where(name => Play.ServerGames?.All(game => !GameName.AreSame(game.Name, name)) ?? true).DefaultIfEmpty(names[0]).ToArray();
            newName = free[UnityEngine.Random.Range(0, free.Length)];
            newCode = "";
            GoTo(Page.NewGame);
        }

        void WriteName() => Write(GameName.Letters, GameName.Append, newName, text =>
        {
            var name = GameName.Clean(text);
            if (name != "") newName = name;
        });

        void WriteCode() => Write(JoinCode.Letters, JoinCode.Append, "", text =>
        {
            if (page == Page.NewGame) newCode = text;
            else
            {
                page = Page.ServerGames;
                Play.Join(selectedGame, text);
            }
        });

        /// <summary>Whoever has just confirmed enters a text, with the keyboard if they have one.</summary>
        void Write(string letters, Func<string, char, string> append, string before, Action<string> take)
        {
            takeText = take;
            entry = new TextEntry(writer, letters, append, !writer.IsGamepad, before);
        }

        void GoOnWriting()
        {
            if (choices.Players.All(player => !player.Share.Equals(writer)))
            {
                StopWriting();
                return;
            }
            var result = entry.Update();
            if (result == TextEntryResult.Open) return;
            var text = entry.Text;
            var isDone = result == TextEntryResult.Done;
            // A game that is protected has one, and a new one may also go without.
            isCodeTooShort = isDone && selected == joinCode && !JoinCode.IsValid(text) && (text != "" || page == Page.JoinCode);
            if (isCodeTooShort) return;
            var hadKeys = entry.IsTyped;
            StopWriting();
            if (isDone) takeText(text);
            // Without keys there is always a letter to confirm, so this is how to do without a Join Code.
            else if (page == Page.NewGame && selected == joinCode && !hadKeys && text == "") newCode = "";
            else if (page == Page.JoinCode) GoBack();
        }

        void StopWriting()
        {
            entry?.Close();
            entry = null;
            isCodeTooShort = false;
        }

        string TextFor(MenuRow row, string otherwise)
        {
            if (entry == null || selected != row) return otherwise;
            // A space at the end would not be seen.
            return entry.Text.Replace(' ', '\u00A0') + (entry.IsTyped ? "_" : $"[{(entry.Letter == ' ' ? '_' : entry.Letter)}]");
        }

        /// <summary>The same game stays selected, even if one above it is gone.</summary>
        void LookForGames()
        {
            if (page == Page.LanGames) Play.LookForLanGames();
            else Play.LookForServerGames();
            if (!gameRows.Contains(selected)) return;
            var place = Games.Take(MostGamesShown).ToList().FindIndex(game => game.IsSameAs(selectedGame));
            selected = place < 0 ? page == Page.LanGames ? open : create : gameRows[place];
        }

        void Join(OpenGame game)
        {
            isTooFull = !game.HasRoomFor(choices.Players.Count);
            if (isTooFull) return;
            if (game.IsProtected && GameOptions.JoinCodeFor(game.Id) == "")
            {
                selectedGame = game;
                GoTo(Page.JoinCode);
                selected = joinCode;
                WriteCode();
            }
            else Play.Join(game);
        }

        /// <summary>One step, whatever is on the screen.</summary>
        void GoBack()
        {
            if (ShowsPreferences) ClosePreferences();
            else if (Play && Play.IsJoining) Play.Leave();
            else if (IsLookingForGames) GoTo(Page.Options);
            else if (!ShowsOptions) GoTo(Page.ServerGames);
            else choices.ThinkAgain();
        }

        /// <summary>The one so many further on, over the end to the beginning and the other way round.</summary>
        static T Next<T>(IReadOnlyList<T> all, T now, int steps) => all[(all.ToList().IndexOf(now) + steps + all.Count) % all.Count];

        void SetUpRace()
        {
            if (entry != null)
            {
                GoOnWriting();
                return;
            }
            if (page == Page.Help)
            {
                ReadHelp();
                return;
            }
            if (!ShowsPreferences)
            {
                // Then all go back, because the new Player still has to choose.
                choices.LetOthersJoin();
                if (!choices.AreAllReady) return;
            }

            foreach (var share in choices.Players.Select(player => player.Share))
            {
                if (share.Pressed(MenuButton.Back))
                {
                    GoBack();
                    return;
                }
                if (Play && Play.IsJoining) continue;
                if (share.Pressed(MenuButton.Up)) Select(-1);
                if (share.Pressed(MenuButton.Down)) Select(1);
                if (share.Pressed(MenuButton.Left)) Change(-1);
                if (share.Pressed(MenuButton.Right)) Change(1);
                if (!share.Pressed(MenuButton.Confirm)) continue;
                if (selected.Do == null) Change(1);
                else
                {
                    writer = share;
                    selected.Do();
                    return;
                }
            }
        }

        void Select(int steps)
        {
            var offered = rows.Where(row => row.CanBeSelected).ToArray();
            selected = Next(offered, selected, steps);
            if (gameRows.Contains(selected)) selectedGame = Games[gameRows.IndexOf(selected)];
        }

        void Change(int steps)
        {
            if (!selected.TryChange(steps)) return;
            // The next game of this PC starts with the same.
            if (!IsGuest) options.SetRaceLike(Settled);
            options.Save();
            Volumes.Set(options);
        }

        void StartRace()
        {
            if (StartProblem != null) return;
            if (NetworkPlay.Together is { } together)
            {
                // It takes everybody there at the same time.
                if (together.AreAllReady) together.StartRace(RaceSetup.NewCup(Settled, tracks, arenas));
                return;
            }
            // They don't care any more why the last network game has ended.
            if (Play) Play.Leave();
            new RaceSetup(choices.Players, options, RaceSetup.NewCup(options, tracks, arenas)).StartRace();
            enabled = false;
        }

        static void Close()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        void Display()
        {
            Show(playerPage, !isSettingUpRace);
            var isReading = page == Page.Help;
            Show(racePage, isSettingUpRace && !isReading);
            help.Display(isReading);
            racePage.EnableInClassList("crowded", ShowsOptions);
            for (var i = 0; i < cards.Count; i++) cards[i].Display(i, i < choices.Players.Count ? choices.Players[i] : null, choices.HasRoom, markers);
            for (var i = 0; i < rows.Count; i++) rows[i].Display(rows[i] == selected);
            show.Display(choices.Players);
            lobby.Display(ShowsPreferences ? null : NetworkPlay.Together?.Players, Settled.Contest == ContestKind.Autoball);
            var isOnServer = NetworkPlay.Together is { IsOnServer: true };
            Show(title, !isOnServer && !isReading);
            Show(gameTitle, isOnServer && !isReading ? TitleOfGame() : "");
            Show(notice, Notice());
            Show(end, isSettingUpRace || !IsAlone ? "" : WhyEnded());
            hint.text = entry != null ? entry.IsTyped ? Texts.Get("menu.how-to-type") : Texts.Get("menu.how-to-spell", NamePanel.KeyFor(writer, MenuButton.Confirm))
                : Texts.Get(isReading ? "menu.how-to-read" : isSettingUpRace ? "menu.how-to-set" : choices.Players.Count > 0 ? "menu.how-to-choose" : "menu.how-to-join");
        }

        /// <summary>With the Join Code for those who still want to come.</summary>
        static string TitleOfGame() => Play.JoinCode == "" ? Play.GameName : $"{Play.GameName}\n{Texts.Get("menu.join-code")}: {Play.JoinCode}";

        /// <summary>What everybody is waiting for, or why something did not work. Empty if there is nothing to say.</summary>
        string Notice()
        {
            var startProblem = StartProblem is { } wrong && ShowsOptions && (isSettingUpRace || !IsAlone) ? Texts.Get($"menu.problem.{wrong}") : "";
            if (!Play) return startProblem;
            if (Play.IsJoining) return Texts.Get(page == Page.LanGames ? "menu.joining" : page == Page.NewGame ? "menu.creating" : "menu.joining-online");
            if (NetworkPlay.Together is { } together)
                return together.IsMissingRace ? Texts.Get("menu.race-is-running")
                    : startProblem != "" ? startProblem
                    : !together.AreAllReady ? Texts.Get("menu.waiting-for-players")
                    : together.IsLeader ? ""
                    : together is { IsOnServer: true, Leader: var (number, name) } ? Texts.Get("menu.waiting-for", Texts.NameOf(name, number)) : Texts.Get("menu.waiting-for-host");
            if (isCodeTooShort) return Texts.Get("menu.code-too-short", JoinCode.FewestLetters, JoinCode.MostLetters);
            if (page == Page.JoinCode) return Texts.Get("menu.asks-for-code", selectedGame.Name);
            if (IsLookingForGames && isTooFull) return Texts.Get("menu.no-room", choices.Players.Count);
            if (startProblem != "") return startProblem;
            if (Play.LastEnd != null) return WhyEnded();
            return page switch
            {
                Page.LanGames => Texts.Get(Games.Count == 0 ? "menu.looking" : "menu.choose-game"),
                Page.ServerGames => Play.ServerProblem is { } problem ? Texts.Get($"menu.end.{problem}")
                    : Texts.Get(Play.ServerGames == null ? "menu.looking-online" : Games.Count == 0 ? "menu.no-games" : "menu.choose-online"),
                _ => ""
            };
        }

        string WhyEnded() => !Play || Play.LastEnd is not { } reason ? ""
            : reason == NetworkGameEnd.NoRoom ? Texts.Get("menu.no-room", choices.Players.Count) : Texts.Get($"menu.end.{reason}");

        /// <summary>What is on the screen once everybody here is ready.</summary>
        enum Page
        {
            Options,
            LanGames,
            ServerGames,

            /// <summary>What a new game on the Server will be called.</summary>
            NewGame,

            /// <summary>Asks for the one of the selected game.</summary>
            JoinCode,

            /// <summary>What this PC decides for itself, whatever is played.</summary>
            Preferences,

            /// <summary>How to play.</summary>
            Help
        }
    }
}
