using System.Collections.Generic;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the Players on this PC their position and their fuel where they look anyway: with a Fuel Ring around
    /// their Vehicle and a number on it, or a blinking pump symbol once the tank is empty. In the finish
    /// the number becomes a large badge.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    // After the camera has moved, so that the numbers don't lag behind.
    [DefaultExecutionOrder(100)]
    public sealed class PlayerRings : MonoBehaviour
    {
        const float SecondsToGrow = 0.6f;
        const float LargestWhenChanged = 1.8f;

        static readonly string[] Medals = { "gold", "silver", "bronze" };

        [SerializeField] Race race;
        [SerializeField] LocalPlayers players;
        [SerializeField] FuelRing ringPrefab;

        readonly List<FuelRing> rings = new List<FuelRing>();
        readonly List<(int position, float changedAt)> shown = new List<(int, float)>();

        void LateUpdate()
        {
            var view = Camera.main;
            if (!view) return;
            var numbers = GetComponent<UIDocument>().rootVisualElement.Q("places");
            while (numbers.childCount < players.Vehicles.Count) Add(numbers, new Label(), "place");

            var beginning = FuelRing.Beginning(view);
            var isOver = race.Clock.Phase == RacePhase.Over;
            for (var i = 0; i < players.Vehicles.Count; i++)
            {
                if (i == rings.Count) AddPlayer(players.Vehicles[i]);
                var middle = players.Vehicles[i].transform.position;
                var radius = FuelRing.Radius * players.Vehicles[i].Size;
                var progress = race.ProgressOf(players.Vehicles[i]);
                rings[i].gameObject.SetActive(race.HasRefuelling && !isOver && !progress.HasFinished);
                if (rings[i].gameObject.activeSelf) rings[i].Show(middle, beginning, radius, progress.Fuel, progress.IsLowOnFuel);

                var number = (Label)numbers[i];
                // Whoever finishes last would never see the badge otherwise.
                Show(number, !isOver || progress.HasFinished);
                ShowPosition(number, i, progress.HasFinished);
                if (progress.IsLimping) number.text = "";
                number.EnableInClassList("empty", progress.IsLimping);
                number.visible = !progress.IsLimping || FuelBlink.IsLit;
                Put(number, numbers.layout.size, view.WorldToViewportPoint(OnGround(middle + beginning * radius)));
            }
        }

        void AddPlayer(Vehicle vehicle)
        {
            rings.Add(Instantiate(ringPrefab, transform));
            shown.Add((race.PositionOf(vehicle), float.NegativeInfinity));
        }

        void ShowPosition(Label number, int player, bool hasFinished)
        {
            var position = race.PositionOf(players.Vehicles[player]);
            if (position != shown[player].position || hasFinished != number.ClassListContains("finished")) shown[player] = (position, Time.time);
            number.text = hasFinished ? Texts.Get($"position.{position}") : position.ToString();
            number.EnableInClassList("finished", hasFinished);
            for (var i = 0; i < Medals.Length; i++) number.EnableInClassList(Medals[i], hasFinished && position == i + 1);
            number.EnableInClassList("first", position == 1);
            var share = Mathf.Clamp01((Time.time - shown[player].changedAt) / SecondsToGrow);
            number.style.scale = Vector2.one * Mathf.Lerp(LargestWhenChanged, 1f, share);
        }

        /// <param name="place">From 0 to 1 across the screen, beginning at the lower left.</param>
        static void Put(Label number, Vector2 screen, Vector3 place)
        {
            var half = number.layout.size / 2f;
            // Without a layout yet there is nowhere to put it.
            if (float.IsNaN(half.x) || float.IsNaN(screen.x)) return;
            number.style.left = Mathf.Clamp(place.x * screen.x, half.x, screen.x - half.x) - half.x;
            number.style.top = Mathf.Clamp((1f - place.y) * screen.y, half.y, screen.y - half.y) - half.y;
        }

        static Vector3 OnGround(Vector3 place) => Ground.At(place)?.point ?? place;
    }
}
