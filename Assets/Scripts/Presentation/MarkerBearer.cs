using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows a Player Marker on a Vehicle: paints it, puts the symbol on its bonnet and dresses the Driver in the same colour.</summary>
    public sealed class MarkerBearer : MonoBehaviour
    {
        static readonly int SymbolId = Shader.PropertyToID("_SymbolMap");
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");

        [SerializeField] PlayerMarkers markers;
        [SerializeField, Tooltip("Needs a material that says where the symbol is")] Renderer bodywork;
        [SerializeField, Tooltip("The helmet and the overalls of the Driver. Their first material gets the colour")] Renderer[] clothes;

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

        /// <param name="number">Of the Player Marker, from 0.</param>
        public void Wear(int number)
        {
            Marker = markers.All[number];
            ShowMarker();
        }

        void ShowMarker()
        {
            // Asking for its material gives it a copy of its own.
            isPainted = true;
            bodywork.material.color = Marker.Colour;
            bodywork.material.SetTexture(SymbolId, Marker.Symbol);

            var colour = new MaterialPropertyBlock();
            colour.SetColor(ColourId, Marker.Colour);
            foreach (var piece in clothes) piece.SetPropertyBlock(colour, 0);
        }

        void OnDestroy()
        {
            if (isPainted) Destroy(bodywork.sharedMaterial);
        }
    }
}
