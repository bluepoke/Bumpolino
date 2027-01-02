using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the symbol of a Power-Up flash above a Vehicle that has just taken it out of a crate.</summary>
    sealed class FoundPowerUps
    {
        const float SecondsToShow = 1.6f;
        const float SecondsOfBlink = 0.4f;
        const float ShareOfBlinkHidden = 0.3f;
        const float SecondsToGrow = 0.15f;

        // m above the middle of the Vehicle.
        const float Above = 2.6f;

        // Of the Vehicle that the Chase View follows, or it would hide the road.
        const float AboveInChase = 3.9f;

        // Pixels, as in its style.
        const float Size = 64f;

        readonly Dictionary<Vehicle, Found> all = new Dictionary<Vehicle, Found>();

        /// <param name="layer">Covers the whole screen.</param>
        public void Show(IEnumerable<Vehicle> vehicles, VisualElement layer, Camera view)
        {
            foreach (var vehicle in vehicles)
            {
                var carried = vehicle.GetComponent<PowerUps>().State.Carried;
                if (!all.TryGetValue(vehicle, out var found))
                    all.Add(vehicle, found = new Found { Carried = new CarriedPowerUp(carried), Symbol = Add(layer, new VisualElement(), "found-power-up") });

                var (powerUp, _) = found.Carried.Follow(carried);
                if (powerUp != PowerUp.None)
                {
                    found.Since = Time.time;
                    ShowPowerUp(found.Symbol, powerUp);
                }
                var seconds = Time.time - found.Since;
                var place = PlaceInView(vehicle, view);
                // Nothing at its edge for those who are not in the picture.
                var isInView = place is { z: > 0f, x: > 0f and < 1f, y: > 0f and < 1f };
                found.Symbol.visible = isInView && !vehicle.IsOut && seconds < SecondsToShow && Mathf.Repeat(seconds, SecondsOfBlink) < SecondsOfBlink * (1f - ShareOfBlinkHidden);
                if (!found.Symbol.visible) continue;
                found.Symbol.style.scale = Vector2.one * Mathf.SmoothStep(0.4f, 1f, seconds / SecondsToGrow);
                Put(found.Symbol, layer.layout.size, view, place);
            }
        }

        /// <summary>Also while it is just hidden, because it blinks.</summary>
        public bool IsFlashing(Vehicle vehicle) => !vehicle.IsOut && all.TryGetValue(vehicle, out var found) && Time.time - found.Since < SecondsToShow;

        /// <summary>Where the symbol for a Vehicle flashes when it finds something.</summary>
        public static Rect PlaceOnScreen(Vehicle vehicle, Vector2 screen, Camera view) =>
            new Rect(OnScreen(screen, view, PlaceInView(vehicle, view)) - Vector2.one * (Size / 2f), Vector2.one * Size);

        static Vector3 PlaceInView(Vehicle vehicle, Camera view) => view.WorldToViewportPoint(vehicle.transform.position + Vector3.up * ((vehicle == ChaseView.SeenFromBehind ? AboveInChase : Above) * vehicle.Size));

        sealed class Found
        {
            public CarriedPowerUp Carried;
            public VisualElement Symbol;
            public float Since = float.NegativeInfinity;
        }
    }
}
