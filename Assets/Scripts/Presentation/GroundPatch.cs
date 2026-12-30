using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Something round and thin that lies on the ground, whatever shape that has.</summary>
    static class GroundPatch
    {
        const int Corners = 32;
        const int Rings = 6;
        const float HeightAboveGround = 0.06f;

        /// <summary>Its texture coordinates run from -1 to 1. To be destroyed by whoever asked for it.</summary>
        /// <param name="middle">What shows it.</param>
        /// <param name="radius">m</param>
        public static Mesh Lay(Transform middle, float radius, string name)
        {
            var below = Ground.At(middle.position);
            var vertices = new List<Vector3>();
            var places = new List<Vector2>();
            var triangles = new List<int>();
            for (var ring = 0; ring <= Rings; ring++)
                for (var corner = 0; corner < Corners; corner++)
                {
                    var angle = corner * 2f * Mathf.PI / Corners;
                    var place = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring / (float)Rings);
                    places.Add(place);
                    vertices.Add(OnGround(new Vector3(place.x, 0f, place.y) * radius));
                    if (ring == 0) continue;
                    var next = (corner + 1) % Corners;
                    var (outer, outerNext, inner, innerNext) = (ring * Corners + corner, ring * Corners + next, (ring - 1) * Corners + corner, (ring - 1) * Corners + next);
                    triangles.AddRange(new[] { inner, outerNext, outer, inner, innerNext, outerNext });
                }
            var laid = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            laid.SetVertices(vertices);
            laid.SetUVs(0, places);
            laid.SetTriangles(triangles, 0);
            return laid;

            Vector3 OnGround(Vector3 beside) =>
                middle.InverseTransformPoint(Ground.Beside(below, middle.TransformPoint(beside)).point + Vector3.up * HeightAboveGround);
        }
    }
}
