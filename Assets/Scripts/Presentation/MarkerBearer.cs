using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows a Player Marker on a Vehicle: paints it and puts the symbol on its bonnet.</summary>
    public sealed class MarkerBearer : MonoBehaviour
    {
        static readonly int SymbolId = Shader.PropertyToID("_SymbolMap");

        [SerializeField] PlayerMarkers markers;
        [SerializeField, Tooltip("Needs a material that says where the symbol is")] Renderer bodywork;

        bool isPainted;

        public PlayerMarker Marker { get; private set; }

        /// <summary>What the bodywork is painted with, except for its colour and the symbol.</summary>
        public Material Paint
        {
            set
            {
                if (isPainted) Destroy(bodywork.sharedMaterial);
                isPainted = false;
                bodywork.sharedMaterial = value;
                if (Marker != null) ShowMarker();
            }
        }

        // A Vehicle that is driven alone gets none from a Race or a network game.
        void Start()
        {
            if (Marker == null) Wear(0);
        }

        /// <param name="place">Counts up from 0 through all Vehicles in the game. Each place has its own Player Marker.</param>
        public void Wear(int place)
        {
            Marker = markers.All[place];
            ShowMarker();
        }

        void ShowMarker()
        {
            // Asking for its material gives it a copy of its own.
            isPainted = true;
            bodywork.material.color = Marker.Colour;
            bodywork.material.SetTexture(SymbolId, Marker.Symbol);
        }

        void OnDestroy()
        {
            if (isPainted) Destroy(bodywork.sharedMaterial);
        }
    }
}
