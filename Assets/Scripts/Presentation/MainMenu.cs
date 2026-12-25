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
        [SerializeField] VehicleModels models;
        [SerializeField] PlayerMarkers markers;
        [SerializeField] VehicleShow show;
        [SerializeField, Tooltip("The names of the scenes")] string[] tracks;

        readonly List<PlayerCard> cards = new List<PlayerCard>();
        readonly List<MenuRow> rows = new List<MenuRow>();
        GameSettings settings;
        PlayerChoices choices;
        VisualElement playerPage;
        VisualElement racePage;
        Label hint;
        int selected;
        bool isSettingUpRace;

        void Start()
        {
            settings = GameSettings.Load();
            if (!tracks.Contains(settings.Track)) settings.Track = tracks[0];
            choices = new PlayerChoices(models, markers.All.Count, settings, RaceSetup.Current?.Players ?? new PlayerChoice[0]);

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
            if (choices.AreAllReady && !isSettingUpRace) selected = rows.Count - 1;
            isSettingUpRace = choices.AreAllReady;
            Display();
        }

        void AddRows()
        {
            var rowsHere = racePage.Q("rows");
            rows.Add(new MenuRow(rowsHere, "track", () => Texts.Get($"track.{settings.Track}"), steps => settings.Track = Next(tracks, settings.Track, steps)));
            rows.Add(new MenuRow(rowsHere, "laps", () => settings.Laps.ToString(), steps => settings.Laps += steps));
            rows.Add(new MenuRow(rowsHere, "bots", () => Texts.Get($"bots.{settings.Bots?.ToString() ?? "none"}"), steps => settings.Bots = Next(BotChoices, settings.Bots, steps)));
            rows.Add(new MenuRow(rowsHere, "refuelling", () => Texts.Get(settings.HasRefuelling ? "menu.on" : "menu.off"), _ => settings.HasRefuelling = !settings.HasRefuelling));
            rows.Add(new MenuRow(rowsHere, "language", () => Texts.Get("language"), steps => Texts.Language = settings.Language = Next(Texts.Languages, Texts.Language, steps)));
            rows.Add(new MenuRow(rowsHere, "start"));
        }

        static readonly BotLevel?[] BotChoices = { null, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard };

        /// <summary>The one so many further on, over the end to the beginning and the other way round.</summary>
        static T Next<T>(IReadOnlyList<T> all, T now, int steps) => all[(all.ToList().IndexOf(now) + steps + all.Count) % all.Count];

        void SetUpRace()
        {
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
                if (rows[selected].Change != null) Change(1);
                else
                {
                    StartRace();
                    return;
                }
            }
        }

        void Change(int steps)
        {
            if (rows[selected].Change == null) return;
            rows[selected].Change(steps);
            settings.Save();
        }

        void StartRace()
        {
            settings.Remember(choices.Players);
            settings.Save();
            new RaceSetup(choices.Players, settings).StartRace();
            enabled = false;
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
