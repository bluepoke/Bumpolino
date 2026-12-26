using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Covers the road in an underpass or a tunnel, with a wall on either side. The land beside an underpass comes up to the walls.
    /// A tunnel leads through a mountain that rises above the Roof. Any Track can have some.
    /// </summary>
    [Serializable]
    public struct Roof
    {
        /// <summary>m. Wide enough to hide where the land drops down to the road.</summary>
        internal const float WallWidth = 1.6f;

        internal const float Thickness = 0.5f;

        // m from the middle of a Vehicle to where it is out of sight. The edge above an entrance also hides what is right before it.
        const float MetresHiddenBefore = 5f;

        public Stretch stretch;
        [Min(Bridge.LeastAbove), Tooltip("m from the road to the roof. Obstacles have to fit through")] public float height;
        [Tooltip("The land leads over it. Needs a mound above the road, and a mountain in its look")] public bool isTunnel;

        /// <summary>Whether a Vehicle in the middle of the road there is beneath it or hidden by its edge.</summary>
        internal bool Reaches(float metres) => metres > stretch.from - MetresHiddenBefore && metres < stretch.to + MetresHiddenBefore;
    }
}
