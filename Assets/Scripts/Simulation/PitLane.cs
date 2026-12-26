using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Leads off to the left of the road, runs beside it and leads back. There is none if its length is 0. Has a row of
    /// Refuelling Bays on either side and room to drive between them.
    /// </summary>
    [Serializable]
    public struct PitLane
    {
        /// <summary>m along the road, at either end.</summary>
        internal const float MetresToLeadOff = 16f;
        const float MetresToTurn = 5f;
        const int BaysPerRow = 4;

        [Tooltip("m along the road from the start line to where it begins, negative if that is before the line")] public float from;
        [Min(0f), Tooltip("m along the road")] public float length;
        [Min(0f), Tooltip("m between the road and the lane, where a wall stands")] public float gap;
        [Min(0f), Tooltip("m between the two rows of bays")] public float aisle;
        [Min(0f), Tooltip("m")] public float bayWidth;

        float Width => aisle + 2f * bayWidth;

        /// <summary>Of each bay in m, across and along the road.</summary>
        public Vector2 BaySize => new Vector2(bayWidth, (length - 2f * MetresToLeadOff) / BaysPerRow);

        /// <summary>The middle of the way between the rows, in m from the middle of the road.</summary>
        /// <param name="edge">m from the middle of the road to its edge.</param>
        public float WayBetweenRows(float edge) => -edge - gap - bayWidth - aisle / 2f;

        /// <summary>The middle of each bay, in m along the road from the start line and from the middle of the road.</summary>
        /// <param name="edge">m from the middle of the road to its edge.</param>
        public IEnumerable<(float metres, float beside)> Bays(float edge)
        {
            if (length <= 2f * MetresToLeadOff) yield break;
            foreach (var row in new[] { gap + bayWidth / 2f, gap + bayWidth * 1.5f + aisle })
                for (var i = 0; i < BaysPerRow; i++)
                    yield return (from + MetresToLeadOff + (i + 0.5f) * BaySize.y, -edge - row);
        }

        /// <summary>The part of the lane that lies beside the road.</summary>
        /// <param name="metres">Along the road from the start line.</param>
        /// <param name="lap">m of the whole road.</param>
        /// <param name="edge">m from the middle of the road to its edge.</param>
        /// <param name="left">Its left edge in m from the middle of the road, negative like everything on the left.</param>
        /// <param name="right">Its right edge, at the most the edge of the road.</param>
        /// <returns>False where there is none.</returns>
        public bool IsThere(float metres, float lap, float edge, out float left, out float right)
        {
            left = right = -edge;
            var along = Mathf.Repeat(metres - from, lap);
            if (along >= length) return false;

            var fromEnd = Mathf.Min(along, length - along);
            left = -edge - (gap + Width) * ShareAt(fromEnd);
            // Only along the bays something separates it from the road.
            if (fromEnd >= MetresToLeadOff) right -= gap;
            return left < right;
        }

        /// <summary>How far it has led off, straight apart from a gentle turn at either end.</summary>
        static float ShareAt(float metres)
        {
            const float Straight = MetresToLeadOff - MetresToTurn;
            // The average over the turn around that place.
            return (Sum(metres) - Sum(metres - MetresToTurn)) / MetresToTurn;

            // Of a straight way from 0 to 1 up to there.
            static float Sum(float to) => to <= 0f ? 0f : to < Straight ? to * to / (2f * Straight) : to - Straight / 2f;
        }
    }
}
