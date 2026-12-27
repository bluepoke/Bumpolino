using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Carries the road over another part of it. A ramp between solid walls leads up at either end. The deck in the
    /// middle is open below. Any Track can have some.
    /// </summary>
    [Serializable]
    public struct Bridge
    {
        // m up or down. More than a road leans, less than there is between the road and the deck above it.
        public const float LevelApart = 2.5f;

        // m. Higher than a Vehicle can hop beneath a deck, lower than one drives on it.
        internal const float LeastAbove = 4.6f;

        // m. Nobody on a Bridge is further below its road, not even while they hop beneath it.
        internal const float LeastBelow = 1f;

        // m that a Vehicle can still drive up at once.
        const float HighestStep = 0.2f;

        // Rise for every m to the side, steeper than any road.
        const float Steepest = 0.35f;

        [Tooltip("From the foot of the first ramp to that of the second one")] public Stretch stretch;
        [Min(1f), Tooltip("m along the road that each ramp takes to get up")] public float ramp;
        [Min(5f), Tooltip("m that the deck is higher than the road would be without it")] public float height;

        /// <summary>m that it raises the road.</summary>
        public float RiseAt(float metres) => stretch.Has(metres) ? height * Mathf.SmoothStep(0f, 1f, FromFoot(metres) / ramp) : 0f;

        /// <summary>From where to where the walls are too high to drive up from beside the road.</summary>
        internal Stretch WalledOff()
        {
            var foot = 0f;
            while (foot < ramp && height * Mathf.SmoothStep(0f, 1f, foot / ramp) < HighestStep) foot++;
            return new Stretch { from = stretch.from + foot, to = stretch.to - foot };
        }

        /// <summary>Whether there is a way through beneath it.</summary>
        public bool IsOpenBelow(float metres) => stretch.Has(metres) && FromFoot(metres) >= ramp;

        float FromFoot(float metres) => Mathf.Min(metres - stretch.from, stretch.to - metres);

        /// <summary>Whether something is above or beneath a Vehicle on another road, rather than further up or down the same one.</summary>
        /// <param name="offset">From the one to the other.</param>
        internal static bool IsBetweenLevels(Vector3 offset)
        {
            var apart = Mathf.Abs(offset.y);
            return apart > LevelApart && apart > Steepest * new Vector2(offset.x, offset.z).magnitude;
        }
    }
}
