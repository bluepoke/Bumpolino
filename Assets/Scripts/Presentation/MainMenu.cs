using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using UnityEngine;
using UnityEngine.UIElements;
using Bumpolino.Simulation;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>The start screen. First the Players join and choose, then they set up the Race together.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        static readonly BotLevel?[] BotChoices = { null, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard };

        /// <summary>Closes the game. Tests, which would end with it, put something else here.</summary>
        public static Action Quit { get; set; } = Close;

        [SerializeField] VehicleModels models;
        [SerializeField] PlayerMarkers markers;
        [SerializeField] VehicleShow show;
        [SerializeField, Tooltip("The names of the scenes")] string[] tracks;

        readonly List<PlayerCard> cards = new List<PlayerCard>();
        readonly List<MenuRow> rows = new List<MenuRow>();
        GameOptions options;
        PlayerChoices choices;
        VisualElement playerPage;
        VisualElement racePage;
        Label hint;
        MenuRow start;
        int selected;
        bool isSettingUpRace;

        void Start()
        {
            options = GameOptions.Load();
            if (!tracks.Contains(options.Track)) options.Track = tracks[0];
            choices = new PlayerChoices(models, markers.All.Count, options, RaceSetup.Current?.Players ?? new PlayerChoice[0]);

            var root = GetComponent<UIDocument>().rootVisualElement;
            playerPage = root.Q("player-page");
            racePage = root.Q("race-page");
            hint = root.Q<Label>("hint");
            for (var i = 0; i < LocalPlayers.MostPlayers; i++) cards.Add(new PlayerCard(playerPage));
            AddRows();
        }

        void Update()
        {
            choices.LeaveOutDisconnected();
            if (isSettingUpRace) SetUpRace();
            else choices.Update();
            // Whoever sets up the Race does it from the next frame on, because they have just pressed something.
            if (choices.AreAllReady && !isSettingUpRace)
            {
                selected = rows.IndexOf(start);
                options.Remember(choices.Players);
                options.Save();
            }
            isSettingUpRace = choices.AreAllReady;
            Display();
        }

        void AddRows()
        {
            var rowsHere = racePage.Q("rows");
            rows.Add(new MenuRow(rowsHere, "track", () => Texts.Get($"track.{options.Track}"), steps => options.Track = Next(tracks, options.Track, steps)));
            rows.Add(new MenuRow(rowsHere, "laps", () => options.Laps.ToString(), steps => options.Laps += steps));
            rows.Add(new MenuRow(rowsHere, "bots", () => Texts.Get($"bots.{options.Bots?.ToString() ?? "none"}"), steps => options.Bots = Next(BotChoices, options.Bots, steps)));
            rows.Add(new MenuRow(rowsHere, "refuelling", () => Texts.Get(options.HasRefuelling ? "menu.on" : "menu.off"), _ => options.HasRefuelling = !options.HasRefuelling));
            rows.Add(new MenuRow(rowsHere, "language", () => Texts.Get("language"), steps => Texts.Language = options.Language = Next(Texts.Languages, Texts.Language, steps)));
            rows.Add(start = new MenuRow(rowsHere, "start", StartRace));
            rows.Add(new MenuRow(rowsHere, "quit", () => Quit()));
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
                    choices.ThinkAgain();
                    return;
                }
                if (share.Pressed(MenuButton.Up)) selected = (selected - 1 + rows.Count) % rows.Count;
                if (share.Pressed(MenuButton.Down)) selected = (selected + 1) % rows.Count;
                if (share.Pressed(MenuButton.Left)) Change(-1);
                if (share.Pressed(MenuButton.Right)) Change(1);
                if (!share.Pressed(MenuButton.Confirm)) continue;
                if (rows[selected].Do == null) Change(1);
                else
                {
                    rows[selected].Do();
                    return;
                }
            }
        }

        void Change(int steps)
        {
            if (rows[selected].Change == null) return;
            rows[selected].Change(steps);
            options.Save();
        }

        void StartRace()
        {
            new RaceSetup(choices.Players, options).StartRace();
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
            for (var i = 0; i < cards.Count; i++) cards[i].Display(i, i < choices.Players.Count ? choices.Players[i] : null, markers);
            for (var i = 0; i < rows.Count; i++) rows[i].Display(i == selected);
            show.Display(choices.Players);
            hint.text = Texts.Get(isSettingUpRace ? "menu.how-to-set" : choices.Players.Count > 0 ? "menu.how-to-choose" : "menu.how-to-join");
        }
    }
}
