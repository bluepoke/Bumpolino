using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>A disc that is laid on the ground, whatever shape that has. Its texture coordinates run from -1 to 1.</summary>
    static class GroundDisc
    {
        const int Corners = 32;
        const int Rings = 6;

        /// <param name="around">Its middle, on the ground.</param>
        /// <param name="radius">m</param>
        /// <param name="height">m above the ground.</param>
        /// <returns>Belongs to the caller, who has to destroy it.</returns>
        public static Mesh Lay(string name, Transform around, float radius, float height)
        {
            var below = Ground.At(around.position);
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

            Vector3 OnGround(Vector3 local)
            {
                var place = around.TransformPoint(local);
                return around.InverseTransformPoint(Ground.Beside(below, place).point + Vector3.up * height);
            }
        }
    }
}
