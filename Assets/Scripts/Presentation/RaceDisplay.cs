using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bumpolino.Presentation
{
    /// <summary>Tells the Players on this PC how to join, when to start, their positions and laps, and the result of the Race.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RaceDisplay : MonoBehaviour
    {
        const float SecondsGreenIsShown = 1.5f;

        [SerializeField] Race race;
        [SerializeField] LocalPlayers players;

        readonly List<Label> positions = new List<Label>();
        readonly List<Label> laps = new List<Label>();
        readonly List<Label> personalMessages = new List<Label>();
        VisualElement lapRow;
        VisualElement messages;
        VisualElement lights;
        List<VisualElement> lamps;
        VisualElement results;
        Label clock;
        Label join;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            lapRow = root.Q("laps");
            messages = root.Q("messages");
            lights = root.Q("lights");
            lamps = lights.Query("lamp").ToList();
            results = root.Q("results");
            clock = root.Q<Label>("clock");
            join = root.Q<Label>("join");
            positions.Clear();
            laps.Clear();
            personalMessages.Clear();
        }

        void Update()
        {
            for (var i = laps.Count; i < players.Vehicles.Count; i++) AddPlayer(players.Vehicles[i]);

            var progresses = players.Vehicles.Select(race.ProgressOf).ToArray();
            var isOver = race.Clock.Phase == RacePhase.Over;
            for (var i = 0; i < progresses.Length; i++)
            {
                positions[i].text = Ordinal(race.PositionOf(players.Vehicles[i]));
                laps[i].text = HowFar(progresses[i]);
                Show(personalMessages[i], isOver ? "" : MessageFor(progresses[i]));
            }
            ShowLights(race.Clock);
            Show(clock, TextFor(race.Clock));
            if (isOver && results.childCount == 0) ListResults();

            // Out of the way once the Race is well under way. Joining still works until the winner has finished.
            var isEarly = progresses.All(progress => progress.LapOf(race.Configuration) == 1);
            Show(join, players.CanJoin && isEarly ? DeviceShare.HowToJoin : "");
            join.EnableInClassList("join-first", progresses.Length == 0);
        }

        void AddPlayer(Vehicle vehicle)
        {
            var colour = vehicle.GetComponent<VehiclePaint>().Colour;
            var plate = AddPlate(lapRow, new VisualElement(), "player", colour);
            positions.Add(Add(plate, new Label(), "position"));
            laps.Add(Add(plate, new Label(), "lap"));
            personalMessages.Add(AddPlate(messages, new Label(), "message", colour));
        }

        void ShowLights(RaceClock now)
        {
            var isGreen = IsGreenShown(now);
            lights.style.display = isGreen || now.Phase == RacePhase.Lights ? DisplayStyle.Flex : DisplayStyle.None;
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
                var row = AddPlate(results, new VisualElement(), "result", vehicle.GetComponent<VehiclePaint>().Colour);
                Add(row, new Label(Ordinal(race.PositionOf(vehicle))), "position");
                Add(row, new Label(NameOf(vehicle)), "name");
                Add(row, new Label(HowFar(race.ProgressOf(vehicle))), "lap");
            }
        }

        string NameOf(Vehicle vehicle) => $"Player {players.Vehicles.TakeWhile(other => other != vehicle).Count() + 1}";

        static string MessageFor(RaceProgress progress) =>
            progress.HasMissedCheckpoint ? "Go back, you missed a part!" : progress.SecondsLeftOfStartBoost > 0f ? "Start Boost!" : "";

        string HowFar(RaceProgress progress) =>
            progress.HasFinished ? "Finished!" : $"Lap {progress.LapOf(race.Configuration)} / {race.Configuration.Laps}";

        // There are never more than eight.
        static string Ordinal(int position) => position switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{position}th" };

        static T AddPlate<T>(VisualElement parent, T plate, string kind, Color colour) where T : VisualElement
        {
            plate.AddToClassList("plate");
            plate.style.borderLeftColor = colour;
            return Add(parent, plate, kind);
        }

        static T Add<T>(VisualElement parent, T element, string kind) where T : VisualElement
        {
            element.name = kind;
            element.pickingMode = PickingMode.Ignore;
            element.AddToClassList(kind);
            parent.Add(element);
            return element;
        }

        static void Show(Label label, string text)
        {
            label.text = text;
            label.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
