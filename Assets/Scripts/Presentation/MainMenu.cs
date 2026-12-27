using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// The start screen. First the Players join and choose, then they set up the Race together. There they can also open
    /// a network game for others on the LAN, or join one, and then see who else is there.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        const int MostGamesShown = 5;

        static readonly BotLevel?[] BotChoices = { null, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard };

        /// <summary>Closes the game. Tests, which would end with it, put something else here.</summary>
        public static Action Quit { get; set; } = Close;

        [SerializeField] VehicleModels models;
        [SerializeField] PlayerMarkers markers;
        [SerializeField] VehicleShow show;
        [SerializeField, Tooltip("The names of the scenes")] string[] tracks;
        [SerializeField, Tooltip("Lets the volume of the sounds be heard when it is changed")] AudioSource example;

        readonly List<PlayerCard> cards = new List<PlayerCard>();
        readonly List<MenuRow> rows = new List<MenuRow>();
        readonly List<MenuRow> gameRows = new List<MenuRow>();
        GameOptions options;
        PlayerChoices choices;
        VisualElement playerPage;
        VisualElement racePage;
        Label hint;
        Label notice;
        Label end;
        LobbyDisplay lobby;
        MenuRow start;
        MenuRow open;
        MenuRow selected;
        LanGame selectedGame;
        bool isSettingUpRace;
        bool isLookingForGames;
        bool isTooFull;

        static NetworkPlay Play => NetworkPlay.Current;

        static bool IsAlone => NetworkPlay.Together == null;

        static bool IsGuest => NetworkPlay.Together is { IsHost: false };

        /// <summary>What the Race will be like. Only the Host decides that.</summary>
        GameOptions Settled => IsGuest ? Play.Options : options;

        /// <summary>Whether the Players here can choose to have a Half of the screen each.</summary>
        bool CanSplitScreen => ShowsOptions && choices.Players.Count == SplitScreen.Halves;

        /// <summary>What the Race will be like, and not the list of games.</summary>
        bool ShowsOptions => !isLookingForGames;

        void Start()
        {
            // The network game goes on with the ones that it knows already.
            options = NetworkPlay.Together is { IsHost: true } together ? together.Options : GameOptions.Load();
            if (!tracks.Contains(options.Track)) options.Track = tracks[0];
            choices = new PlayerChoices(models, markers.All.Count, options, RaceSetup.Current?.Players ?? new PlayerChoice[0]);

            var root = GetComponent<UIDocument>().rootVisualElement;
            playerPage = root.Q("player-page");
            racePage = root.Q("race-page");
            hint = root.Q<Label>("hint");
            notice = root.Q<Label>("notice");
            end = root.Q<Label>("end");
            lobby = new LobbyDisplay(root.Q("lobby"), markers);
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
            if (!isSettingUpRace || !IsAlone) isLookingForGames = false;
            if (isLookingForGames) LookForGames();
            if (!selected.CanBeSelected) selected = isLookingForGames ? open : start.CanBeSelected ? start : rows.Find(row => row.CanBeSelected && row.Do != null);
            Display();
        }

        void Remember()
        {
            options.Remember(choices.Players);
            options.Save();
        }

        void AddRows()
        {
            var page = racePage.Q("rows");
            AddOption("cup", () => ShowsOptions, () => Texts.Get(Settled.IsCup ? "menu.on" : "menu.off"), _ => options.IsCup = !options.IsCup);
            AddOption("track", () => ShowsOptions && !Settled.IsCup, () => Texts.Get($"track.{Settled.Track}"), steps => options.Track = Next(tracks, options.Track, steps));
            AddOption("laps", () => ShowsOptions, () => Settled.Laps.ToString(), steps => options.Laps += steps);
            AddOption("bots", () => ShowsOptions, () => Texts.Get($"bots.{Settled.Bots?.ToString() ?? "none"}"), steps => options.Bots = Next(BotChoices, options.Bots, steps));
            AddOption("refuelling", () => ShowsOptions, () => Texts.Get(Settled.HasRefuelling ? "menu.on" : "menu.off"), _ => options.HasRefuelling = !options.HasRefuelling);
            // Those are up to each PC.
            AddOption("view", () => CanSplitScreen, () => Texts.Get(options.HasSplitScreen ? "menu.split-screen" : "menu.shared-zoom"), _ => options.HasSplitScreen = !options.HasSplitScreen, isShared: false);
            AddOption("halves", () => CanSplitScreen && options.HasSplitScreen, TextForHalves, _ => options.AreHalvesSwapped = !options.AreHalvesSwapped, isShared: false);
            AddOption("music", () => ShowsOptions, () => TextForVolume(options.MusicVolume), steps => options.MusicVolume += steps, isShared: false);
            AddOption("sounds", () => ShowsOptions, () => TextForVolume(options.SoundVolume), ChangeSoundVolume, isShared: false);
            AddOption("resolution", () => ShowsOptions, TextForResolution, ChangeResolution, isShared: false);
            AddOption("language", () => ShowsOptions && IsAlone, () => Texts.Get("language"), steps => Texts.Language = options.Language = Next(Texts.Languages, Texts.Language, steps));
            rows.Add(start = new MenuRow(page, "start", () => ShowsOptions && !IsGuest, StartRace));
            rows.Add(new MenuRow(page, "lan", () => ShowsOptions && IsAlone && Play, ShowGames));
            rows.Add(new MenuRow(page, "quit", () => ShowsOptions && IsAlone, () => Quit()));
            rows.Add(new MenuRow(page, "close-game", () => !IsAlone && !IsGuest, () => Play.Leave()));
            rows.Add(new MenuRow(page, "leave-game", () => IsGuest, () => Play.Leave()));

            for (var i = 0; i < MostGamesShown; i++)
            {
                var number = i;
                gameRows.Add(new MenuRow(page, () => Play.LanGames[number].Name, () => TextFor(Play.LanGames[number]),
                    () => isLookingForGames && number < Play.LanGames.Count, () => Join(Play.LanGames[number])));
            }
            rows.AddRange(gameRows);
            rows.Add(open = new MenuRow(page, "open-game", () => isLookingForGames, () => Play.Open(choices, options)));
            rows.Add(new MenuRow(page, "back", () => isLookingForGames, GoBack));
            selected = start;

            void AddOption(string what, Func<bool> isOffered, Func<string> value, Action<int> change, bool isShared = true) =>
                rows.Add(new MenuRow(page, what, isOffered, value, change, () => !isShared || !IsGuest));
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
            return now.Equals(GameResolution.Monitor.Own) ? Texts.Get("menu.own-resolution", now) : now.ToString();
        }

        void ChangeResolution(int steps)
        {
            var next = Next(GameResolution.Offered, GameResolution.Of(options), steps);
            options.Resolution = next.Equals(GameResolution.Monitor.Own) ? null : next;
            GameResolution.Set(options);
        }

        void ChangeSoundVolume(int steps)
        {
            options.SoundVolume += steps;
            example.Play();
        }

        static string TextFor(LanGame game) => $"{game.Players}/{Lobby.MostPlayers}"
            + (!game.HasRoomFor(1) ? $", {Texts.Get("menu.full")}" : game.IsRaceRunning ? $", {Texts.Get("menu.racing")}" : "");

        void ShowGames()
        {
            isLookingForGames = true;
            isTooFull = false;
        }

        /// <summary>The same game stays selected, even if one above it is gone.</summary>
        void LookForGames()
        {
            Play.LookForLanGames();
            if (!gameRows.Contains(selected)) return;
            var place = Play.LanGames.Take(MostGamesShown).ToList().FindIndex(game => game.IsSameAs(selectedGame));
            selected = place < 0 ? open : gameRows[place];
        }

        void Join(LanGame game)
        {
            isTooFull = !game.HasRoomFor(choices.Players.Count);
            if (!isTooFull) Play.Join(game);
        }

        /// <summary>One step, whatever is on the screen.</summary>
        void GoBack()
        {
            if (Play && Play.IsJoining) Play.Leave();
            else if (isLookingForGames) isLookingForGames = false;
            else choices.ThinkAgain();
        }

        /// <summary>The one so many further on, over the end to the beginning and the other way round.</summary>
        static T Next<T>(IReadOnlyList<T> all, T now, int steps) => all[(all.ToList().IndexOf(now) + steps + all.Count) % all.Count];

        void SetUpRace()
        {
            // Then all go back, because the new Player still has to choose.
            choices.LetOthersJoin();
            if (!choices.AreAllReady) return;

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
                    selected.Do();
                    return;
                }
            }
        }

        void Select(int steps)
        {
            var offered = rows.Where(row => row.CanBeSelected).ToArray();
            selected = Next(offered, selected, steps);
            if (gameRows.Contains(selected)) selectedGame = Play.LanGames[gameRows.IndexOf(selected)];
        }

        void Change(int steps)
        {
            if (!selected.TryChange(steps)) return;
            options.Save();
            Volumes.Set(options);
        }

        void StartRace()
        {
            if (NetworkPlay.Together is { } together)
            {
                // It takes everybody there at the same time.
                if (together.AreAllReady) together.StartRace(RaceSetup.NewCup(options, tracks));
                return;
            }
            // They don't care any more why the last network game has ended.
            if (Play) Play.Leave();
            new RaceSetup(choices.Players, options, RaceSetup.NewCup(options, tracks)).StartRace();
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
            Show(racePage, isSettingUpRace);
            racePage.EnableInClassList("crowded", CanSplitScreen);
            for (var i = 0; i < cards.Count; i++) cards[i].Display(i, i < choices.Players.Count ? choices.Players[i] : null, choices.HasRoom, markers);
            for (var i = 0; i < rows.Count; i++) rows[i].Display(rows[i] == selected);
            show.Display(choices.Players);
            lobby.Display(NetworkPlay.Together?.Players);
            Show(notice, Notice());
            Show(end, isSettingUpRace || !IsAlone ? "" : WhyEnded());
            hint.text = Texts.Get(isSettingUpRace ? "menu.how-to-set" : choices.Players.Count > 0 ? "menu.how-to-choose" : "menu.how-to-join");
        }

        /// <summary>What everybody is waiting for, or why something did not work. Empty if there is nothing to say.</summary>
        string Notice()
        {
            if (!Play) return "";
            if (Play.IsJoining) return Texts.Get("menu.joining");
            if (NetworkPlay.Together is { } together)
                return together.IsMissingRace ? Texts.Get("menu.race-is-running")
                    : !together.AreAllReady ? Texts.Get("menu.waiting-for-players")
                    : together.IsHost ? "" : Texts.Get("menu.waiting-for-host");
            if (isLookingForGames && isTooFull) return Texts.Get("menu.no-room", choices.Players.Count);
            if (Play.LastEnd != null) return WhyEnded();
            return isLookingForGames ? Texts.Get(Play.LanGames.Count == 0 ? "menu.looking" : "menu.choose-game") : "";
        }

        string WhyEnded() => !Play || Play.LastEnd is not { } reason ? ""
            : reason == NetworkGameEnd.NoRoom ? Texts.Get("menu.no-room", choices.Players.Count) : Texts.Get($"menu.end.{reason}");
    }
}
