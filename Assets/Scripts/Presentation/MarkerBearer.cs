using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows a Player Marker on a Vehicle: paints it and puts the symbol on its bonnet.</summary>
    public sealed class MarkerBearer : MonoBehaviour
    {
        static readonly int SymbolId = Shader.PropertyToID("_SymbolMap");

        [SerializeField] PlayerMarkers markers;
        [SerializeField, Tooltip("Needs a material that says where the symbol is")] Renderer bodywork;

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
            bodywork.material.color = Marker.Colour;
            bodywork.material.SetTexture(SymbolId, Marker.Symbol);
        }

        // Asking for its material gave it a copy of its own.
        void OnDestroy() => Destroy(bodywork.material);
    }
}
