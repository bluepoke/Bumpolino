using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Covers the road in an underpass or a tunnel, with a wall on either side that holds back the land. Any Track can
    /// have some.
    /// </summary>
    [Serializable]
    public struct Roof
    {
        /// <summary>m. Wide enough to hide where the land drops down to the road.</summary>
        internal const float WallWidth = 1.6f;

        internal const float Thickness = 0.5f;

        // m from the middle of a Vehicle to its ends.
        const float HalfVehicle = 2f;

        public Stretch stretch;
        [Min(4.6f), Tooltip("m from the road to the roof. Obstacles have to fit through")] public float height;

        /// <summary>Whether a Vehicle in the middle of the road there is beneath it, even if only with one end.</summary>
        internal bool Reaches(float metres) => metres > stretch.from - HalfVehicle && metres < stretch.to + HalfVehicle;
    }
}
