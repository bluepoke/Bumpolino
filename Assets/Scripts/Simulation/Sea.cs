using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Water along the north of a Track, into which the land falls away. A Track without one has a depth of 0.</summary>
    [Serializable]
    public struct Sea
    {
        const float MetresOfBays = 34f;
        const float DepthOfBays = 5f;

        // Anywhere away from 0, where the noise mirrors itself.
        static readonly Vector2 PlaceInNoise = new Vector2(100f, 7.5f);

        [Tooltip("m to the north of the middle of the world where the land begins to fall")] public float shore;
        [Tooltip("m that the shore moves north for every m to the east")] public float slant;
        [Min(1f), Tooltip("m from there to where it is deepest")] public float width;
        [Min(0f), Tooltip("m from the Track down to the bottom")] public float depth;
        [Min(0f), Tooltip("m from the Track down to the water")] public float level;

        public bool IsThere => depth > 0f;

        /// <summary>How far the land has fallen away at a place. 0 on land, 1 where it is deepest.</summary>
        public float ShareAt(float x, float z)
        {
            if (!IsThere) return 0f;
            var bay = DepthOfBays * (Mathf.PerlinNoise(PlaceInNoise.x + x / MetresOfBays, PlaceInNoise.y) - 0.5f);
            return Mathf.SmoothStep(0f, 1f, (z - shore - slant * x - bay) / width);
        }
    }
}
