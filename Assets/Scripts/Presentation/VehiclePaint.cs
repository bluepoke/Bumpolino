using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Paints the bodywork so that Vehicles can be told apart. Stands in for the colour of the Player Marker.</summary>
    public sealed class VehiclePaint : MonoBehaviour
    {
        static readonly string[] Colours =
        {
            "#E8504A", "#3E8EDE", "#FFC845", "#5DBB63", "#A66BD4", "#FF8F3F", "#3CC8C8", "#F28AB8"
        };

        [SerializeField] Renderer[] bodywork;

        public Color Colour { get; private set; }

        /// <param name="place">Counts up from 0 through all Vehicles in the game.</param>
        public void Paint(int place)
        {
            ColorUtility.TryParseHtmlString(Colours[place % Colours.Length], out var colour);
            Colour = colour;
            foreach (var part in bodywork) part.material.color = colour;
        }

        // Asking for its material gave each part a copy of its own.
        void OnDestroy()
        {
            foreach (var part in bodywork) Destroy(part.material);
        }
    }
}
