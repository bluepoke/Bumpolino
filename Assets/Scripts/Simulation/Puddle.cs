using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Slippery and slows Vehicles down a little. Roughly an ellipse with a wavy edge. In an Arena the metres count from its lower edge as if a road led up through its middle.</summary>
    [Serializable]
    public struct Puddle
    {
        [Min(0f), Tooltip("m along the road from the start line to its middle")] public float metres;
        [Tooltip("m from the middle of the road to its middle, positive to the right")] public float beside;
        [Min(1f), Tooltip("m along the road")] public float length;
        [Min(1f), Tooltip("m across the road")] public float width;

        /// <summary>The place on its edge in a direction, in m to the right of and beyond its middle.</summary>
        /// <param name="angle">In radians, 0 is to the right.</param>
        public Vector2 EdgeAt(float angle) =>
            new Vector2(Mathf.Cos(angle) * width / 2f, Mathf.Sin(angle) * length / 2f) * ShareAt(angle);

        /// <param name="offset">m to the right of and beyond its middle.</param>
        public bool Has(Vector2 offset)
        {
            var inCircle = new Vector2(offset.x / (width / 2f), offset.y / (length / 2f));
            return inCircle.magnitude < ShareAt(Mathf.Atan2(inCircle.y, inCircle.x));
        }

        /// <summary>How far the edge reaches out, 1 at the most. Different for every puddle.</summary>
        float ShareAt(float angle) => 0.84f + 0.1f * Mathf.Sin(2f * angle + metres) + 0.06f * Mathf.Sin(5f * angle + 2f * metres);
    }
}
