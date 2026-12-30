using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>What everything that is built along the edge of an Arena has to know.</summary>
    static class ArenaEdge
    {
        // m. Any will do that is not wider than the narrowest corner.
        const float ToFindWayOut = 0.5f;

        /// <summary>Away from the Arena, at a place at its edge.</summary>
        public static Vector3 WayOut(Arena arena, Vector3 edge) => (edge - arena.Inside(edge, ToFindWayOut)).normalized;

        /// <summary>What is left of an area inside of an outline.</summary>
        /// <param name="outline">Clockwise as seen from above, and so is the area.</param>
        public static IReadOnlyList<Vector3> CutOff(IReadOnlyList<Vector3> area, IReadOnlyList<Vector3> outline)
        {
            for (var i = 0; i < outline.Count; i++)
            {
                var (from, along) = (outline[i], outline[(i + 1) % outline.Count] - outline[i]);
                var left = new List<Vector3>();
                for (var corner = 0; corner < area.Count; corner++)
                {
                    var (a, b) = (area[corner], area[(corner + 1) % area.Count]);
                    var (insideA, insideB) = (Inwards(a), Inwards(b));
                    if (insideA >= 0f) left.Add(a);
                    if (insideA * insideB < 0f) left.Add(Vector3.Lerp(a, b, insideA / (insideA - insideB)));
                }
                area = left;

                float Inwards(Vector3 place) => Vector3.Cross(along, place - from).y;
            }
            return area;
        }
    }
}
