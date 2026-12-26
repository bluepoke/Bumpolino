using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Something built beside, above or beneath the road of a Track, made of faces with four corners.</summary>
    public abstract class TrackShape
    {
        /// <summary>m that walls reach into the ground.</summary>
        protected const float DepthOfWalls = 2f;

        public readonly List<Vector3> Vertices = new List<Vector3>();

        /// <summary>Corners of triangles. All that Vehicles can hit.</summary>
        public abstract IEnumerable<int> Solid { get; }

        /// <param name="facing">Roughly where it can be seen from.</param>
        protected void AddFace(List<int> triangles, Vector3 facing, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var first = Vertices.Count;
            Vertices.AddRange(new[] { a, b, c, d });
            // One side can have no length, such as at the foot of a ramp.
            var normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(d - b, c - b);
            triangles.AddRange(Vector3.Dot(normal, facing) > 0f
                ? new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 }
                : new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }
    }
}
