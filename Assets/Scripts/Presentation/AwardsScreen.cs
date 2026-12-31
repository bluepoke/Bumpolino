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
    /// Shows which Award every Player has got, and for what. In a single Race it follows some time after the results, and in
    /// a Cup only after the ceremony at its end. Anyone on this PC can skip it, and then the results are there again.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    // After the question of what is next, which must not take the button that skips the Awards as its answer.
    [DefaultExecutionOrder(10)]
    public sealed class AwardsScreen : MonoBehaviour
    {
        // Enough to read the results, which come back afterwards.
        const float SecondsOfResults = 5f;
        const float SecondsOfCeremony = 6f;

        // Whoever presses something at that moment means something else.
        const float SecondsToLetGo = 1f;

        /// <summary>So many get larger plates below each other.</summary>
        const int MostInOneColumn = 4;

        [SerializeField] Contest race;
        [SerializeField, Tooltip("Comes before them. None if there is no such thing")] CupCeremony ceremony;

        VisualElement whole;
        VisualElement awards;
        VisualElement list;
        Label goOn;

        // As long as the results could have been seen by then.
        float? ceremonySince;
        float shownSince;
        bool isDone;

        // Settled at the start, because the next Race is set up while this one is still shown.
        bool isLastRace;

        public bool IsShowing { get; private set; }

        /// <summary>Whether they still have to be shown and skipped after the Race.</summary>
        public bool IsAwaited => isLastRace && !isDone && Players.Length > 0;

        void Awake() => isLastRace = RaceSetup.Current?.Stage is not { IsLastRace: false };

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            whole = root.Q("race-display");
            awards = root.Q("awards");
            list = root.Q("awards-list");
            goOn = root.Q<Label>("awards-continue");
        }

        void Update()
        {
            if (!IsAwaited || !SplitScreen.AreResultsDue(race)) return;
            var now = SplitScreen.SecondsOfResults(race);
            if (!IsShowing)
            {
                if (!IsTimeToBegin(now)) return;
                Begin();
                shownSince = now;
            }
            if (now < shownSince + SecondsToLetGo) return;
            goOn.text = Texts.Get("award.continue");
            goOn.AddToClassList("selected");
            if (DeviceShare.Connected().Any(share => share.Pressed(MenuButton.Confirm))) Finish();
        }

        Vehicle[] Players => race.Standings.Where(vehicle => race.PlayerNumberOf(vehicle) != null).OrderBy(race.PlayerNumberOf).ToArray();

        bool IsTimeToBegin(float now)
        {
            // From the Host they may arrive a little late.
            if (Players.Any(vehicle => race.AwardOf(vehicle) == null)) return false;
            if (!ceremony || !(ceremony.IsAwaited || ceremony.IsShowing)) return now >= SecondsOfResults;
            if (ceremony.IsShowing) ceremonySince ??= now;
            return now >= ceremonySince + SecondsOfCeremony;
        }

        void Begin()
        {
            IsShowing = true;
            var players = Players;
            Add(list, new Label(Texts.Get("award.heading")), "heading");
            var plates = Add(list, new VisualElement(), "award-plates");
            plates.EnableInClassList("few", players.Length <= MostInOneColumn);
            foreach (var vehicle in players)
                if (race.AwardOf(vehicle) is { } given) AddAward(plates, vehicle, given);
            Show(awards, true);
            whole.AddToClassList("shows-awards");
        }

        void AddAward(VisualElement plates, Vehicle vehicle, GivenAward given)
        {
            var plate = Add(plates, new VisualElement(), "award");
            plate.AddToClassList("plate");
            Add(plate, new VisualElement(), "award-picture").AddToClassList($"award-{given.Award}");
            var texts = Add(plate, new VisualElement(), "award-texts");
            var player = Add(texts, new VisualElement(), "award-player");
            AddSymbol(player, vehicle.GetComponent<MarkerBearer>().Marker);
            Add(player, new NameLabel { text = Texts.NameOf(race.PlayerNameOf(vehicle), race.PlayerNumberOf(vehicle) ?? 0) }, "award-player-name");
            Add(texts, new Label(Texts.Get($"award.{given.Award}")), "award-name");
            Add(texts, new Label(Texts.Get($"award.{given.Award}.for", given.Number)), "award-reason");
        }

        void Finish()
        {
            isDone = true;
            IsShowing = false;
            Show(awards, false);
            whole.RemoveFromClassList("shows-awards");
        }
    }
}
