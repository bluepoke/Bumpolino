using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bumpolino.Presentation
{
    /// <summary>Tells the Players on this PC how to join and choose a Vehicle, when to start, their positions, laps and fuel, and the result of the Race.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RaceDisplay : MonoBehaviour
    {
        const float SecondsGreenIsShown = 1.5f;

        [SerializeField] Race race;
        [SerializeField] LocalPlayers players;

        readonly List<Label> positions = new List<Label>();
        readonly List<Label> laps = new List<Label>();
        readonly List<VisualElement> fuelGauges = new List<VisualElement>();
        readonly List<Label> personalMessages = new List<Label>();
        VisualElement playerDisplays;
        VisualElement messages;
        VisualElement lights;
        List<VisualElement> lamps;
        VisualElement results;
        Label clock;
        Label choose;
        Label join;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            playerDisplays = root.Q("player-displays");
            messages = root.Q("messages");
            lights = root.Q("lights");
            lamps = lights.Query("lamp").ToList();
            results = root.Q("results");
            clock = root.Q<Label>("clock");
            choose = root.Q<Label>("choose");
            join = root.Q<Label>("join");
            positions.Clear();
            laps.Clear();
            fuelGauges.Clear();
            personalMessages.Clear();
        }

        void Update()
        {
            for (var i = laps.Count; i < players.Vehicles.Count; i++) AddPlayer(players.Vehicles[i]);

            var progresses = players.Vehicles.Select(race.ProgressOf).ToArray();
            var isOver = race.Clock.Phase == RacePhase.Over;
            for (var i = 0; i < progresses.Length; i++)
            {
                var isChoosing = race.Clock.Phase == RacePhase.Gathering;
                Show(positions[i], isChoosing ? "" : Ordinal(race.PositionOf(players.Vehicles[i])));
                laps[i].text = isChoosing ? $"< {players.Vehicles[i].Model.name} >" : HowFar(progresses[i]);
                ShowFuel(fuelGauges[i], progresses[i]);
                Show(personalMessages[i], isOver ? "" : MessageFor(progresses[i]), around: personalMessages[i].parent);
            }
            ShowLights(race.Clock);
            Show(clock, TextFor(race.Clock));
            Show(choose, race.Clock.Phase == RacePhase.Gathering && progresses.Length > 0 ? "Steer left or right to choose a Vehicle" : "");
            if (isOver && results.childCount == 0) ListResults();

            // Out of the way once the Race is well under way. Without Bots, joining still works until the winner has finished.
            var isEarly = progresses.All(progress => progress.LapOf(race.Configuration) == 1);
            Show(join, players.CanJoin && isEarly ? DeviceShare.HowToJoin : "");
            join.EnableInClassList("join-first", progresses.Length == 0);
        }

        void AddPlayer(Vehicle vehicle)
        {
            var plate = AddPlate(playerDisplays, "player", vehicle);
            positions.Add(Add(plate, new Label(), "position"));
            laps.Add(Add(plate, new Label(), "lap"));
            fuelGauges.Add(AddFuelGauge(plate));
            personalMessages.Add(Add(AddPlate(messages, "personal", vehicle), new Label(), "message"));
        }

        static VisualElement AddFuelGauge(VisualElement plate)
        {
            var gauge = Add(plate, new VisualElement(), "fuel");
            Add(gauge, new VisualElement(), "pump");
            Add(Add(gauge, new VisualElement(), "tank"), new VisualElement(), "fuel-level");
            return gauge;
        }

        void ShowFuel(VisualElement gauge, RaceProgress progress)
        {
            Show(gauge, race.HasRefuelling && race.Clock.Phase != RacePhase.Gathering);
            gauge.Q("fuel-level").style.height = Length.Percent(progress.Fuel * 100f);
            gauge.EnableInClassList("low", progress.IsLowOnFuel);
        }

        void ShowLights(RaceClock now)
        {
            var isGreen = IsGreenShown(now);
            Show(lights, isGreen || now.Phase == RacePhase.Lights);
            for (var i = 0; i < lamps.Count; i++)
            {
                lamps[i].EnableInClassList("red", i < now.RedLights);
                lamps[i].EnableInClassList("green", isGreen);
            }
        }

        static bool IsGreenShown(RaceClock now) => now.Phase == RacePhase.Underway && now.SecondsInPhase < SecondsGreenIsShown;

        string TextFor(RaceClock now) => now.Phase switch
        {
            RacePhase.Gathering when players.Vehicles.Count > 0 => $"The Race starts in {Mathf.CeilToInt(now.SecondsLeft)}",
            RacePhase.Underway when IsGreenShown(now) => "Go!",
            RacePhase.LastChance => $"The Race ends in {Mathf.CeilToInt(now.SecondsLeft)}",
            _ => ""
        };

        void ListResults()
        {
            foreach (var vehicle in race.Standings)
            {
                var row = AddPlate(results, "result", vehicle);
                Add(row, new Label(Ordinal(race.PositionOf(vehicle))), "position");
                Add(row, new Label(NameOf(vehicle)), "name");
                Add(row, new Label(HowFar(race.ProgressOf(vehicle))), "lap");
            }
        }

        string NameOf(Vehicle vehicle) =>
            players.Vehicles.Contains(vehicle) ? $"Player {players.Vehicles.TakeWhile(other => other != vehicle).Count() + 1}" : "Bot";

        static string MessageFor(RaceProgress progress) =>
            progress.HasMissedCheckpoint ? "Go back, you missed a part!"
            : progress.IsLimping ? "Tank empty! Go to the Pit Lane"
            : progress.SecondsLeftOfStartBoost > 0f ? "Start Boost!" : "";

        string HowFar(RaceProgress progress) =>
            progress.HasFinished ? "Finished!" : $"Lap {progress.LapOf(race.Configuration)}/{race.Configuration.Laps}";

        // There are never more than eight.
        static string Ordinal(int position) => position switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{position}th" };

        /// <summary>A row that begins with the Player Marker of a Vehicle.</summary>
        static VisualElement AddPlate(VisualElement parent, string kind, Vehicle vehicle)
        {
            var plate = Add(parent, new VisualElement(), kind);
            plate.AddToClassList("plate");
            var marker = vehicle.GetComponent<MarkerBearer>().Marker;
            var symbol = Add(plate, new VisualElement(), "symbol");
            symbol.style.backgroundColor = marker.Colour;
            symbol.style.backgroundImage = marker.Symbol;
            return plate;
        }

        static T Add<T>(VisualElement parent, T element, string kind) where T : VisualElement
        {
            element.name = kind;
            element.pickingMode = PickingMode.Ignore;
            element.AddToClassList(kind);
            parent.Add(element);
            return element;
        }

        /// <param name="around">Is hidden together with the label if there is no text.</param>
        static void Show(Label label, string text, VisualElement around = null)
        {
            label.text = text;
            Show(around ?? label, text != "");
        }

        static void Show(VisualElement element, bool isShown) => element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
