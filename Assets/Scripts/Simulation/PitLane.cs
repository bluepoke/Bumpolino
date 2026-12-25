using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Leads off to the left of the road, runs beside it and leads back. There is none if its length is 0.</summary>
    [Serializable]
    public struct PitLane
    {
        const float MetresToLeadOff = 14f;

        [Tooltip("m along the road from the start line to where it begins, negative if that is before the line")] public float from;
        [Min(0f), Tooltip("m along the road")] public float length;
        [Min(0f), Tooltip("m of grass between the road and the lane")] public float gap;
        [Min(0f), Tooltip("m")] public float width;

        /// <summary>The part of the lane that lies beside the road.</summary>
        /// <param name="metres">Along the road from the start line.</param>
        /// <param name="lap">m of the whole road.</param>
        /// <param name="edge">m from the middle of the road to its edge.</param>
        /// <param name="left">Its left edge in m from the middle of the road, negative like everything on the left.</param>
        /// <param name="right">Its right edge, at the most the edge of the road.</param>
        /// <returns>False where there is none.</returns>
        public bool IsBesideRoad(float metres, float lap, float edge, out float left, out float right)
        {
            left = right = -edge;
            var along = Mathf.Repeat(metres - from, lap);
            if (along >= length) return false;

            var share = Mathf.SmoothStep(0f, 1f, Mathf.Min(along, length - along) / MetresToLeadOff);
            left = -edge - (gap + width) * share;
            right = Mathf.Min(-edge, left + width);
            return share > 0f;
        }
    }
}
