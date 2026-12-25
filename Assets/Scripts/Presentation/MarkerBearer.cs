using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows a Player Marker on a Vehicle: paints it and puts the symbol on its roof.</summary>
    public sealed class MarkerBearer : MonoBehaviour
    {
        [SerializeField] PlayerMarkers markers;
        [SerializeField] Renderer[] painted;
        [SerializeField, Tooltip("Lies on the roof, or on a roof plate if there is no closed roof")] Renderer symbol;

        public PlayerMarker Marker { get; private set; }

        // A Vehicle that is driven alone gets none from a Race or a network game.
        void Start()
        {
            if (Marker == null) Wear(0);
        }

        /// <param name="place">Counts up from 0 through all Vehicles in the game. Each place has its own Player Marker.</param>
        public void Wear(int place)
        {
            Marker = markers.All[place];
            foreach (var part in painted) part.material.color = Marker.Colour;
            symbol.material.mainTexture = Marker.Symbol;
        }

        // Asking for its material gave each part a copy of its own.
        void OnDestroy()
        {
            foreach (var part in painted) Destroy(part.material);
            Destroy(symbol.material);
        }
    }
}
