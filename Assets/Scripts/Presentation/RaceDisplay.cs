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
    /// <summary>Tells the Players on this PC when to start, their positions, laps, fuel and Power-Ups, and the result of the Race.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RaceDisplay : MonoBehaviour
    {
        const float SecondsGreenIsShown = 1.5f;

        // Of the screen, for each Player.
        const float LeastWidthPerDisplay = 410f;

        [SerializeField] Race race;
        [SerializeField] LocalPlayers players;

        readonly List<Label> positions = new List<Label>();
        readonly List<Label> laps = new List<Label>();
        readonly List<VisualElement> fuelGauges = new List<VisualElement>();
        readonly List<VisualElement> powerUps = new List<VisualElement>();
        readonly List<Label> personalMessages = new List<Label>();
        VisualElement playerDisplays;
        VisualElement messages;
        VisualElement lights;
        List<VisualElement> lamps;
        VisualElement results;
        Label clock;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            playerDisplays = root.Q("player-displays");
            messages = root.Q("messages");
            lights = root.Q("lights");
            lamps = lights.Query("lamp").ToList();
            results = root.Q("results");
            clock = root.Q<Label>("clock");
            positions.Clear();
            laps.Clear();
            fuelGauges.Clear();
            powerUps.Clear();
            personalMessages.Clear();
        }

        void Update()
        {
            for (var i = laps.Count; i < players.Vehicles.Count; i++) AddPlayer(players.Vehicles[i]);

            var progresses = players.Vehicles.Select(race.ProgressOf).ToArray();
            var isOver = race.Clock.Phase == RacePhase.Over;
            for (var i = 0; i < progresses.Length; i++)
            {
                Show(positions[i], Ordinal(race.PositionOf(players.Vehicles[i])));
                laps[i].text = HowFar(progresses[i]);
                Show(fuelGauges[i], race.HasRefuelling);
                ShowFuel(fuelGauges[i], progresses[i]);
                ShowPowerUp(powerUps[i], players.Vehicles[i].GetComponent<PowerUps>().State.Carried);
                Show(personalMessages[i], isOver ? "" : MessageFor(progresses[i]), around: personalMessages[i].parent);
            }
            playerDisplays.EnableInClassList("tight", playerDisplays.layout.width < LeastWidthPerDisplay * progresses.Length);
            ShowLights(race.Clock);
            Show(clock, TextFor(race.Clock));
            if (isOver && results.childCount == 0) ListResults();
        }

        void AddPlayer(Vehicle vehicle)
        {
            var plate = AddPlate(playerDisplays, "player", vehicle);
            positions.Add(Add(plate, new Label(), "position"));
            laps.Add(Add(plate, new Label(), "lap"));
            fuelGauges.Add(AddFuelGauge(plate));
            powerUps.Add(Add(plate, new VisualElement(), "power-up"));
            personalMessages.Add(Add(AddPlate(messages, "personal", vehicle), new Label(), "message"));
        }

        static VisualElement AddFuelGauge(VisualElement plate)
        {
            var gauge = Add(plate, new VisualElement(), "fuel");
            Add(Add(gauge, new VisualElement(), "tank"), new VisualElement(), "fuel-level");
            Add(gauge, new VisualElement(), "pump");
            return gauge;
        }

        void ShowFuel(VisualElement gauge, RaceProgress progress)
        {
            gauge.Q("fuel-level").style.height = Length.Percent(progress.Fuel * 100f);
            gauge.EnableInClassList("low", progress.IsLowOnFuel);
        }

        static void ShowPowerUp(VisualElement slot, PowerUp carried)
        {
            slot.EnableInClassList("turbo", carried == PowerUp.Turbo);
            slot.EnableInClassList("oil-slick", carried == PowerUp.OilSlick);
            slot.EnableInClassList("shield", carried == PowerUp.Shield);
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
            RacePhase.Gathering when players.Vehicles.Count > 0 => Texts.Get("race.starts-in", Mathf.CeilToInt(now.SecondsLeft)),
            RacePhase.Underway when IsGreenShown(now) => Texts.Get("race.go"),
            RacePhase.LastChance => Texts.Get("race.ends-in", Mathf.CeilToInt(now.SecondsLeft)),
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
            players.Vehicles.Contains(vehicle) ? Texts.Get("player", players.Vehicles.TakeWhile(other => other != vehicle).Count() + 1) : Texts.Get("bot");

        static string MessageFor(RaceProgress progress) =>
            progress.HasMissedCheckpoint ? Texts.Get("race.missed")
            : progress.IsLimping ? Texts.Get("race.empty")
            : progress.SecondsLeftOfStartBoost > 0f ? Texts.Get("race.boost") : "";

        string HowFar(RaceProgress progress) =>
            progress.HasFinished ? Texts.Get("race.finished") : Texts.Get("race.lap", progress.LapOf(race.Configuration), race.Configuration.Laps);

        static string Ordinal(int position) => Texts.Get($"position.{position}");

        /// <summary>A row that begins with the Player Marker of a Vehicle.</summary>
        static VisualElement AddPlate(VisualElement parent, string kind, Vehicle vehicle)
        {
            var plate = Add(parent, new VisualElement(), kind);
            plate.AddToClassList("plate");
            AddSymbol(plate, vehicle.GetComponent<MarkerBearer>().Marker);
            return plate;
        }
    }
}
