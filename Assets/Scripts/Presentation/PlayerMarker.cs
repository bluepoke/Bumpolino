using System;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>A pair of colour and symbol that shows who controls a Vehicle.</summary>
    [Serializable]
    public sealed class PlayerMarker
    {
        [SerializeField] Color colour;
        [SerializeField, Tooltip("White with a dark outline, on nothing")] Texture2D symbol;

        public Color Colour => colour;

        public Texture2D Symbol => symbol;
    }
}
