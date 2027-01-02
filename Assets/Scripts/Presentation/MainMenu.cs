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
    /// The start screen. It asks for one thing after the other: the way to play, what the contest is like, who plays, and at last what
    /// depends on them. A network game on the LAN or on the Server has its Lobby there instead, from which the Leader sets up the contest.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        const int MostGamesShown = 8;

        static readonly BotChoice?[] BotChoices = { null, BotChoice.Easy, BotChoice.Medium, BotChoice.Hard, BotChoice.Mixed };

        // With the picture of its tile.
        static readonly (ContestKind kind, string picture)[] Contests =
        {
            (ContestKind.Race, "race-in-bend"), (ContestKind.Derby, "derby-crash"), (ContestKind.Autoball, "autoball-goal"), (ContestKind.Knockout, "knockout-ejector-seat")
        };

        static readonly GraphicsQuality[] GraphicsQualities = { GraphicsQuality.High, GraphicsQuality.Medium, GraphicsQuality.Low };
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
        readonly List<MenuTile> contestTiles = new List<MenuTile>();
        readonly List<MenuTile> smallTiles = new List<MenuTile>();
        readonly List<MenuRow> gameRows = new List<MenuRow>();
        GameOptions options;
        PlayerChoices choices;
        VisualElement playerPage;
        VisualElement racePage;
        VisualElement tiles;
        StepBar steps;
        Label summary;
        Label summaryOptions;
        Label title;
        Label gameTitle;
        Label hint;
        Label notice;
        Label end;
        LobbyDisplay lobby;
        HelpScreen help;
        MenuTile lanTile;
        MenuTile serverTile;
        MenuTile preferencesTile;
        MenuTile helpTile;
        MenuRow goOn;
        MenuRow letBotsIn;
        MenuRow start;
        MenuRow preferencesRow;
        MenuRow helpRow;
        MenuRow open;
        MenuRow create;
        MenuRow gameName;
        MenuRow joinCode;
        MenuRow confirmGame;
        MenuEntry selected;
        OpenGame selectedGame;
        bool isTooFull;
        Page page;

        // Where the Preferences or the help were opened.
        Page opener;

        // Where the options of the contest were opened.
        Page beforeOptions;

        // In the frame before. Otherwise a network game has just begun or ended.
        bool wasAlone = true;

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
        bool CanSplitScreen => page is Page.Start or Page.Lobby && choices.Players.Count == SplitScreen.Halves;

        /// <summary>Whether the only Player here can choose to follow their Vehicle in the Chase View.</summary>
        bool CanChase => page is Page.Start or Page.Lobby && choices.Players.Count == 1 && Settled.Contest is ContestKind.Race or ContestKind.Knockout;

        /// <summary>Why the contest can't be started with those who are here. Null if it can.</summary>
        StartProblem? StartProblem => ContestRules.ProblemWith(Settled.Contest, TeamsHere, Settled.Bots != null);

        /// <summary>Of all who are going to take part, on every PC.</summary>
        Team[] TeamsHere => NetworkPlay.Together is { } together ? together.Players.Select(player => player.Team ?? default).ToArray() : choices.Players.Select(player => player.Team).ToArray();

        /// <summary>What the contest will be like. In a network game only the Leader gets there.</summary>
        bool ShowsOptions => page == Page.Options;

        bool ShowsPreferences => page == Page.Preferences;

        /// <summary>Nobody has to play yet to do something there, and nobody joins by it.</summary>
        bool IsForEverybody => page is Page.WaysToPlay or Page.Options or Page.Preferences or Page.Help;

        /// <summary>What was chosen on the first page.</summary>
        PlayedOn PlayedOn => Play ? options.PlayedOn : PlayedOn.ThisPC;

        /// <summary>Where this PC goes on once everybody here is ready.</summary>
        Page AfterPlayers => !IsAlone ? Page.Lobby : PlayedOn switch
        {
            PlayedOn.Lan => Page.LanGames,
            PlayedOn.Server => Page.ServerGames,
            _ => Page.Start
        };

        /// <summary>Whether only Bots are missing for the contest.</summary>
        bool WouldBotsHelp => StartProblem != null && Settled.Bots == null && ContestRules.ProblemWith(Settled.Contest, TeamsHere, hasBots: true) == null;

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
            tiles = root.Q("tiles");
            steps = new StepBar(root.Q("steps"));
            summary = root.Q<Label>("summary-contest");
            summaryOptions = root.Q<Label>("summary-options");
            title = root.Q<Label>("title");
            gameTitle = root.Q<Label>("game-title");
            hint = root.Q<Label>("hint");
            notice = root.Q<Label>("notice");
            end = root.Q<Label>("end");
            lobby = new LobbyDisplay(root.Q("lobby"), markers);
            help = new HelpScreen(root.Q("help"), actions, models);
            for (var i = 0; i < LocalPlayers.MostPlayers; i++) cards.Add(new PlayerCard(playerPage));
            AddTiles();
            AddRows();
            // Whoever comes from a network game stays in it, or is told why it has ended.
            page = !IsAlone || Play && Play.LastEnd != null ? Page.Players : Page.WaysToPlay;
            selected = FirstSelected;
        }

        void Update()
        {
            // What has been chosen counts now.
            if (Play && Play.IsTravelling)
            {
                // With the Player Markers that they have got in the end, in case they have to join again.
                if (choices.AreAllReady && page != Page.Players) Remember();
                page = Page.Players;
                return;
            }
            GameResolution.Follow(options);
            choices.LeaveOutDisconnected();
            if (page != Page.Players) ReadDevices();
            else if (!choices.Update(canGoBack: IsAlone))
            {
                page = PlayedOn == PlayedOn.ThisPC ? Page.Options : Page.WaysToPlay;
                // Otherwise this page would be left out if only those who are ready stay.
                choices.ThinkAgain();
            }
            // On the way to the Track already, or closed.
            if (!enabled) return;
            if (Play) Play.Share(choices);
            Follow();
            if (page != Page.NewGame && page != Page.JoinCode) StopWriting();
            if (IsLookingForGames) LookForGames();
            if (page is not (Page.Help or Page.Players) && !selected.IsOffered) selected = FirstSelected;
            Display();
        }

        /// <summary>Goes to another page if somebody has joined or thinks again, or if this PC has got into a network game or out of it.</summary>
        void Follow()
        {
            // Whatever has happened meanwhile counts when they are closed.
            if (page is Page.Preferences or Page.Help) return;
            var hasLostGame = IsAlone && !wasAlone && page is Page.WaysToPlay or Page.Options;
            wasAlone = IsAlone;
            if (IsAlone && page == Page.Lobby || hasLostGame) page = AfterPlayers;
            else if (!IsAlone && page != Page.Players && (page is not (Page.WaysToPlay or Page.Options) || IsGuest)) page = Page.Lobby;
            var isBeforePlayers = IsAlone && page is Page.WaysToPlay or Page.Options;
            if (!choices.AreAllReady && !isBeforePlayers) page = Page.Players;
            else if (choices.AreAllReady && page == Page.Players)
            {
                page = AfterPlayers;
                selected = FirstSelected;
                Remember();
            }
        }

        /// <summary>What was chosen the last time, or what is most likely wanted on a page. In the Lobby that is to start, or to leave if that is up to somebody else.</summary>
        MenuEntry FirstSelected => page switch
        {
            Page.WaysToPlay when IsAlone && PlayedOn == PlayedOn.Lan => lanTile,
            Page.WaysToPlay when IsAlone && PlayedOn == PlayedOn.Server => serverTile,
            Page.WaysToPlay => contestTiles[Array.FindIndex(Contests, contest => contest.kind == Settled.Contest)],
            Page.Options => goOn,
            Page.Start or Page.Lobby when letBotsIn.IsOffered => letBotsIn,
            Page.Start => start,
            Page.LanGames => open,
            Page.NewGame => confirmGame,
            Page.JoinCode => joinCode,
            Page.Preferences => rows.Find(row => row.IsOffered),
            _ => create.IsOffered ? create : start.IsOffered ? start : rows.Find(row => row.IsOffered && row.Do != null && row != preferencesRow && row != helpRow)
        };

        void Remember()
        {
            options.Remember(choices.Players);
            options.Save();
        }

        void AddTiles()
        {
            // The Leader of a network game only chooses the contest there.
            bool AreAllOffered() => page == Page.WaysToPlay && IsAlone;
            var big = Elements.Add(tiles, new VisualElement(), "tile-line");
            foreach (var (kind, picture) in Contests) contestTiles.Add(new MenuTile(big, $"contest.{kind}", () => page == Page.WaysToPlay, () => Choose(kind), picture, $"contest.{kind}.about"));
            var small = Elements.Add(tiles, new VisualElement(), "tile-line");
            smallTiles.Add(lanTile = new MenuTile(small, "menu.lan", () => AreAllOffered() && Play, () => Choose(PlayedOn.Lan)));
            smallTiles.Add(serverTile = new MenuTile(small, "menu.online", () => AreAllOffered() && Play, () => Choose(PlayedOn.Server)));
            smallTiles.Add(preferencesTile = new MenuTile(small, "menu.preferences", AreAllOffered, () => Open(Page.Preferences)));
            smallTiles.Add(helpTile = new MenuTile(small, "menu.help", AreAllOffered, () => Open(Page.Help)));
            smallTiles.Add(new MenuTile(small, "menu.quit", AreAllOffered, () => Quit()));
        }

        void AddRows()
        {
            var list = racePage.Q("rows");
            AddOption("cup", () => ShowsOptions && GameOptions.HasCup(Settled.Contest), () => Texts.Get(Settled.IsCup ? "menu.on" : "menu.off"), _ => Settled.IsCup = !Settled.IsCup);
            AddOption("track", () => ShowsOptions && !Settled.IsCup && Settled.Contest is ContestKind.Race or ContestKind.Knockout, () => Texts.Get($"track.{Settled.Track}"), steps => Settled.Track = Next(tracks, Settled.Track, steps));
            AddOption("arena", () => ShowsOptions && !Settled.IsCup && Settled.Contest == ContestKind.Derby, () => Texts.Get($"arena.{Settled.Arena}"), steps => Settled.Arena = Next(arenas, Settled.Arena, steps));
            AddOption("weather", () => ShowsOptions, () => Texts.Get($"weather.{Settled.Weather}"), steps => Settled.Weather = Next(WeatherChoices, Settled.Weather, steps));
            AddOption("laps", () => ShowsOptions && Settled.Contest == ContestKind.Race, () => Settled.Laps.ToString(), steps => Settled.Laps += steps);
            AddOption("bots", () => ShowsOptions, () => Texts.Get($"bots.{Settled.Bots?.ToString() ?? "none"}"), steps => Settled.Bots = Next(BotChoices, Settled.Bots, steps));
            AddOption("refuelling", () => ShowsOptions && Settled.Contest == ContestKind.Race, () => Texts.Get(Settled.HasRefuelling ? "menu.on" : "menu.off"), _ => Settled.HasRefuelling = !Settled.HasRefuelling);
            rows.Add(goOn = new MenuRow(list, () => Texts.Get(IsAlone ? "menu.go-on" : "race.lobby"), null, () => page == Page.Options, () => page = IsAlone ? Page.Players : Page.Lobby));
            rows.Add(letBotsIn = new MenuRow(list, "let-bots-in", () => page is Page.Start or Page.Lobby && !IsGuest && WouldBotsHelp, LetBotsIn));
            // Those are up to each PC.
            for (var i = 0; i < LocalPlayers.MostPlayers; i++)
            {
                var number = i;
                rows.Add(new MenuRow(list, () => Texts.Get("menu.team", NameOf(number)), () => page is Page.Start or Page.Lobby && Settled.Contest == ContestKind.Autoball && number < choices.Players.Count,
                    () => Texts.Get($"team.{choices.Players[number].Team}"), _ => choices.Players[number].ChangeTeam()));
            }
            AddOption("view", () => CanSplitScreen, () => Texts.Get(options.HasSplitScreen ? "menu.split-screen" : "menu.shared-zoom"), _ => options.HasSplitScreen = !options.HasSplitScreen);
            AddOption("view", () => CanChase, () => Texts.Get(options.HasChaseView ? "menu.chase-view" : "menu.shared-zoom"), _ => options.HasChaseView = !options.HasChaseView);
            AddOption("halves", () => CanSplitScreen && options.HasSplitScreen, TextForHalves, _ => options.AreHalvesSwapped = !options.AreHalvesSwapped);
            AddOption("music", () => ShowsPreferences, () => TextForVolume(options.MusicVolume), steps => options.MusicVolume += steps);
            AddOption("sounds", () => ShowsPreferences, () => TextForVolume(options.SoundVolume), ChangeSoundVolume);
            AddOption("language", () => ShowsPreferences && IsAlone, () => Texts.Get("language"), steps => Texts.Language = options.Language = Next(Texts.Languages, Texts.Language, steps));
            AddOption("resolution", () => ShowsPreferences, TextForResolution, ChangeResolution);
            AddOption("graphics", () => ShowsPreferences, () => Texts.Get($"graphics.{options.GraphicsQuality}"), ChangeGraphicsQuality);
            AddSwitch("screen-shake", () => options.HasScreenShake, isOn => options.HasScreenShake = isOn);
            AddSwitch("rumble", () => options.HasRumble, isOn => options.HasRumble = isOn);
            AddSwitch("highlights", () => options.HasHighlights, isOn => options.HasHighlights = isOn);
            rows.Add(start = new MenuRow(list, () => Texts.Get($"contest.{Settled.Contest}.start"), null, () => page == Page.Start || page == Page.Lobby && !IsGuest, StartRace));
            rows.Add(new MenuRow(list, "change-mode", () => page == Page.Lobby && !IsGuest, () => page = Page.WaysToPlay));
            rows.Add(new MenuRow(list, "change-options", () => page == Page.Lobby && !IsGuest, OpenOptions));
            rows.Add(preferencesRow = new MenuRow(list, "preferences", () => page == Page.Lobby, () => Open(Page.Preferences)));
            rows.Add(helpRow = new MenuRow(list, "help", () => page == Page.Lobby, () => Open(Page.Help)));
            rows.Add(new MenuRow(list, "close-game", () => page == Page.Lobby && !IsAlone && !IsGuest && !Play.IsOnServer, () => Play.Leave()));
            rows.Add(new MenuRow(list, "leave-game", () => page == Page.Lobby && IsGuest && !Play.IsOnServer, () => Play.Leave()));
            rows.Add(new MenuRow(list, "leave-online", () => page == Page.Lobby && NetworkPlay.Together is { IsOnServer: true }, () => Play.Leave()));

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
            rows.Add(new MenuRow(list, "back", () => IsLookingForGames || page is Page.NewGame or Page.JoinCode or Page.Preferences, () => GoBack(writer)));

            void AddOption(string what, Func<bool> isOffered, Func<string> value, Action<int> change) =>
                rows.Add(new MenuRow(list, () => Texts.Get($"menu.{what}"), isOffered, value, change));

            void AddSwitch(string what, Func<bool> isOn, Action<bool> set) =>
                AddOption(what, () => ShowsPreferences, () => Texts.Get(isOn() ? "menu.on" : "menu.off"), _ => set(!isOn()));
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

        void ChangeGraphicsQuality(int steps)
        {
            options.GraphicsQuality = Next(GraphicsQualities, options.GraphicsQuality, steps);
            GraphicsLevels.Set(options);
        }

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

        /// <summary>Goes on with a contest on this PC, or in the network game that it is in.</summary>
        void Choose(ContestKind contest)
        {
            Settled.Contest = contest;
            if (IsAlone) options.PlayedOn = PlayedOn.ThisPC;
            SaveContest();
            OpenOptions();
            // They don't care any more why the last network game has ended.
            if (Play && IsAlone) Play.Leave();
        }

        void OpenOptions()
        {
            beforeOptions = page;
            page = Page.Options;
        }

        void Choose(PlayedOn game)
        {
            options.PlayedOn = game;
            Save();
            GoTo(Page.Players);
        }

        void LetBotsIn()
        {
            Settled.LetBotsIn();
            SaveContest();
        }

        /// <summary>The Preferences or the help, only on this PC. Whatever goes on in a network game goes on.</summary>
        void Open(Page next)
        {
            opener = page;
            page = next;
            if (next == Page.Help) help.GoToFirstPage();
        }

        void CloseAgain()
        {
            selected = (page, opener) switch
            {
                (Page.Help, Page.Lobby) => helpRow,
                (Page.Help, _) => helpTile,
                (_, Page.Lobby) => preferencesRow,
                _ => preferencesTile
            };
            page = opener;
        }

        void ReadHelp()
        {
            foreach (var share in DeviceShare.Connected())
            {
                if (share.Pressed(MenuButton.Left)) help.Turn(-1);
                if (share.Pressed(MenuButton.Right)) help.Turn(1);
                var goesOn = share.Pressed(MenuButton.Confirm);
                if (share.Pressed(MenuButton.Back) || goesOn && help.IsOnLastPage)
                {
                    CloseAgain();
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
            else if (page == Page.JoinCode) GoBack(writer);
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
        /// <param name="share">Of the one who wants to.</param>
        void GoBack(DeviceShare share)
        {
            if (Play && Play.IsJoining)
            {
                Play.Leave();
                return;
            }
            switch (page)
            {
                case Page.Preferences or Page.Help:
                    CloseAgain();
                    break;
                case Page.WaysToPlay when !IsAlone:
                    page = Page.Lobby;
                    break;
                case Page.WaysToPlay:
                    // There is nothing before that, so this is how the first one can leave.
                    choices.Leave(share);
                    break;
                case Page.Options:
                    page = beforeOptions;
                    break;
                case Page.NewGame or Page.JoinCode:
                    GoTo(Page.ServerGames);
                    break;
                default:
                    if (IsLookingForGames) Play.Leave();
                    // Others may come back.
                    isTooFull = false;
                    choices.ThinkAgain();
                    break;
            }
        }

        /// <summary>The one so many further on, over the end to the beginning and the other way round.</summary>
        static T Next<T>(IReadOnlyList<T> all, T now, int steps) => all[(all.ToList().IndexOf(now) + steps + all.Count) % all.Count];

        /// <summary>Does what was pressed in this frame, on every page but that of the Players.</summary>
        void ReadDevices()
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
            if (!IsForEverybody)
            {
                // Then all go back, because the new Player still has to choose.
                choices.LetOthersJoin();
                if (!choices.AreAllReady) return;
            }

            foreach (var share in (IsForEverybody ? DeviceShare.Connected() : choices.Players.Select(player => player.Share)).ToArray())
            {
                if (share.Pressed(MenuButton.Back))
                {
                    GoBack(share);
                    return;
                }
                if (Play && Play.IsJoining) continue;
                if (page == Page.WaysToPlay) SelectTile(share);
                else
                {
                    if (share.Pressed(MenuButton.Up)) Select(-1);
                    if (share.Pressed(MenuButton.Down)) Select(1);
                    if (share.Pressed(MenuButton.Left)) Change(-1);
                    if (share.Pressed(MenuButton.Right)) Change(1);
                }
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
            var offered = rows.Where(row => row.IsOffered).ToArray();
            selected = Next<MenuEntry>(offered, selected, steps);
            if (selected is MenuRow row && gameRows.Contains(row)) selectedGame = Games[gameRows.IndexOf(row)];
        }

        /// <summary>The next tile in the direction that is pressed. Up and down that is the one nearest to it in the other line.</summary>
        void SelectTile(DeviceShare share)
        {
            var lines = new[] { contestTiles, smallTiles }.Select(line => line.Where(tile => tile.IsOffered).ToArray()).Where(line => line.Length > 0).ToArray();
            var here = Array.FindIndex(lines, line => line.Contains(selected));
            var place = Array.IndexOf(lines[here], selected);
            if (share.Pressed(MenuButton.Left)) selected = Next(lines[here], lines[here][place], -1);
            else if (share.Pressed(MenuButton.Right)) selected = Next(lines[here], lines[here][place], 1);
            else if (share.Pressed(MenuButton.Up) || share.Pressed(MenuButton.Down))
            {
                var other = lines[(here + 1) % lines.Length];
                selected = other[Mathf.FloorToInt((place + 0.5f) / lines[here].Length * other.Length)];
            }
        }

        void Change(int steps)
        {
            if (!selected.TryChange(steps)) return;
            if (ShowsOptions) SaveContest();
            else Save();
        }

        /// <summary>The next game of this PC starts with the same. Whoever only takes over the lead keeps what they have chosen themselves.</summary>
        void SaveContest()
        {
            options.SetRaceLike(Settled);
            Save();
        }

        void Save()
        {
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
            var isReading = page == Page.Help;
            Show(playerPage, page == Page.Players);
            Show(tiles, page == Page.WaysToPlay);
            Show(racePage, page is not (Page.Players or Page.WaysToPlay or Page.Help));
            help.Display(isReading);
            racePage.EnableInClassList("crowded", page == Page.Lobby);
            DisplaySteps();
            foreach (var tile in contestTiles.Concat(smallTiles)) tile.Display(tile == selected);
            Show(summary, page is Page.Start or Page.Lobby ? Texts.Get($"contest.{Settled.Contest}") : "", summary.parent);
            summaryOptions.text = TextForOptions();
            for (var i = 0; i < cards.Count; i++) cards[i].Display(i, i < choices.Players.Count ? choices.Players[i] : null, choices.HasRoom, markers);
            for (var i = 0; i < rows.Count; i++) rows[i].Display(rows[i] == selected);
            show.Display(choices.Players);
            lobby.Display(page == Page.Lobby ? NetworkPlay.Together?.Players : null, Settled.Contest == ContestKind.Autoball);
            var isOnServer = NetworkPlay.Together is { IsOnServer: true };
            Show(title, !isOnServer && !isReading);
            Show(gameTitle, isOnServer && !isReading ? TitleOfGame() : "");
            Show(notice, Notice());
            Show(end, page == Page.Players && IsAlone ? WhyEnded() : "");
            hint.text = entry != null ? entry.IsTyped ? Texts.Get("menu.how-to-type") : Texts.Get("menu.how-to-spell", NamePanel.KeyFor(writer, MenuButton.Confirm))
                : Texts.Get(page switch
                {
                    Page.Help => "menu.how-to-read",
                    Page.WaysToPlay => !IsAlone ? "menu.how-to-change" : choices.Players.Count > 0 ? "menu.how-to-leave" : "menu.how-to-select",
                    Page.Players => choices.Players.Count > 0 ? "menu.how-to-choose" : "menu.how-to-join",
                    _ => "menu.how-to-set"
                });
        }

        /// <summary>The pages one after the other, on the way that was chosen or is just selected. The Leader sets up the contest as a part of the Lobby.</summary>
        void DisplaySteps()
        {
            var isChoosing = page == Page.WaysToPlay && IsAlone;
            var isNetworkGame = isChoosing ? selected == lanTile || selected == serverTile : !IsAlone || PlayedOn != PlayedOn.ThisPC;
            var isOnServer = IsAlone ? PlayedOn == PlayedOn.Server : Play.IsOnServer;
            var way = Texts.Get(isChoosing ? "menu.contest" : !isNetworkGame ? $"contest.{options.Contest}" : isOnServer ? "menu.online" : "menu.lan");
            var names = isNetworkGame ? new[] { way, Texts.Get("menu.step-players"), Texts.Get("menu.step-games"), Texts.Get("menu.step-lobby") }
                : new[] { way, Texts.Get("menu.step-options"), Texts.Get("menu.step-players"), Texts.Get("menu.step-start") };
            var here = page switch
            {
                Page.WaysToPlay or Page.Options when !IsAlone => 3,
                Page.WaysToPlay => 0,
                Page.Options => 1,
                Page.Players => isNetworkGame ? 1 : 2,
                Page.Start or Page.Lobby => 3,
                Page.LanGames or Page.ServerGames or Page.NewGame or Page.JoinCode => 2,
                _ => -1
            };
            steps.Display(here < 0 ? new string[0] : names, here);
        }

        /// <summary>What the contest will be like, in short.</summary>
        string TextForOptions()
        {
            var isRace = Settled.Contest == ContestKind.Race;
            var parts = new List<string>();
            if (Settled.IsCup) parts.Add(Texts.Get("menu.cup"));
            else if (Settled.Contest == ContestKind.Derby) parts.Add(Texts.Get($"arena.{Settled.Arena}"));
            else if (Settled.Contest != ContestKind.Autoball) parts.Add(Texts.Get($"track.{Settled.Track}"));
            parts.Add(Texts.Get($"weather.{Settled.Weather}"));
            if (isRace) parts.Add($"{Texts.Get("menu.laps")}: {Settled.Laps}");
            parts.Add($"{Texts.Get("menu.bots")}: {Texts.Get($"bots.{Settled.Bots?.ToString() ?? "none"}")}");
            if (isRace) parts.Add($"{Texts.Get("menu.refuelling")}: {Texts.Get(Settled.HasRefuelling ? "menu.on" : "menu.off")}");
            return string.Join("  ·  ", parts);
        }

        /// <summary>With the Join Code for those who still want to come.</summary>
        static string TitleOfGame() => Play.JoinCode == "" ? Play.GameName : $"{Play.GameName}\n{Texts.Get("menu.join-code")}: {Play.JoinCode}";

        /// <summary>What everybody is waiting for, or why something did not work. Empty if there is nothing to say.</summary>
        string Notice()
        {
            var startProblem = StartProblem is { } wrong && page is Page.Start or Page.Lobby ? Texts.Get($"menu.problem.{wrong}") : "";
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

        enum Page
        {
            /// <summary>The tiles, from which everything begins.</summary>
            WaysToPlay,

            /// <summary>What the contest will be like.</summary>
            Options,

            /// <summary>Who plays on this PC, and with what.</summary>
            Players,

            /// <summary>What depends on the Players, and the start on this PC alone.</summary>
            Start,

            /// <summary>In a network game, together with those on the other PCs.</summary>
            Lobby,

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
