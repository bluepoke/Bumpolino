using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the River of a Track. Tells its material how deep the water is everywhere, for the colour and the foam at
    /// the banks, and which way it flows.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RiverLook : TrackLook
    {
        // m
        const float MostFromMiddle = 9f;

        protected override void Build()
        {
            var vertices = new List<Vector3>();
            var depths = new List<Vector2>();
            var courses = new List<Vector2>();
            var corners = new Dictionary<Vector2Int, int>();
            var triangles = new List<int>();
            var river = Track.River;
            // Spreads from the middle until the ground rises out of the water.
            var squares = new HashSet<Vector2Int>();
            var next = new Queue<Vector2Int>();
            foreach (var point in river.Line) Reach(Vector2Int.FloorToInt(new Vector2(point.x, point.z)));
            while (next.Count > 0)
            {
                var square = next.Dequeue();
                var (near, right, far, opposite) = (Corner(square), Corner(square + Vector2Int.right), Corner(square + Vector2Int.up), Corner(square + Vector2Int.one));
                triangles.AddRange(new[] { near, far, right, right, far, opposite });
                if (Mathf.Max(depths[near].x, depths[right].x, depths[far].x, depths[opposite].x) < 0f) continue;
                foreach (var way in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    if (river.NearestTo(square.x + way.x, square.y + way.y).distance < MostFromMiddle) Reach(square + way);
            }

            void Reach(Vector2Int square)
            {
                if (squares.Add(square)) next.Enqueue(square);
            }

            var filter = GetComponent<MeshFilter>();
            Show(filter, "River", vertices, triangles);
            filter.sharedMesh.SetUVs(0, depths);
            filter.sharedMesh.SetUVs(1, courses);

            int Corner(Vector2Int at)
            {
                if (corners.TryGetValue(at, out var known)) return known;
                var (distance, along, level) = river.NearestTo(at.x, at.y);
                var place = new Vector3(at.x, Track.transform.position.y + level, at.y);
                var ahead = river.Line[Mathf.Min((int)along + 1, river.Line.Count - 1)] - river.Line[Mathf.Max((int)along - 1, 0)];
                var offset = place - river.Line[(int)along];
                var side = Mathf.Sign(ahead.z * offset.x - ahead.x * offset.z);
                vertices.Add(place);
                depths.Add(new Vector2(place.y - Track.Land.HeightAt(place.x, place.z), 0f));
                courses.Add(new Vector2(distance * side, along));
                return corners[at] = vertices.Count - 1;
            }
        }
    }
}
