using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A way of its own that a moving Obstacle takes over land and road. It either leads back to its beginning, or whatever
    /// takes it disappears into the ground at the end and comes out of it at the beginning again.
    /// </summary>
    [Serializable]
    public sealed class Route
    {
        // m
        const float LengthOfEnds = 3f;
        const float DepthOfEnds = 2.6f;
        const float MetresBetweenPoints = 0.5f;

        // The road lies a little above the land.
        const float HeightAboveLand = 0.06f;

        [SerializeField, Tooltip("Seen from above, in m")] Vector2[] corners = { };
        [SerializeField, Min(0f), Tooltip("m by which corners are rounded off")] float radius;
        [SerializeField, Tooltip("Leads back to the first corner")] bool isLoop;

        Vector2[] points;

        /// <summary>m, seen from above.</summary>
        public float Length => (Points.Length - 1) * MetresBetweenPoints;

        // Evenly spread. The last one of a loop is the first one again.
        Vector2[] Points => points ??= Spread(RoundedOff());

        /// <summary>Upright on the ground and looking along the way. Counts on after a whole round.</summary>
        /// <param name="metres">From the first corner, seen from above.</param>
        internal Pose PoseAt(double metres, Land land)
        {
            var here = (float)(metres % Length);
            var point = Mathf.Min((int)(here / MetresBetweenPoints), Points.Length - 2);
            var share = here / MetresBetweenPoints - point;
            var place = Vector2.Lerp(Points[point], Points[point + 1], share);
            var way = Vector2.Lerp(WayAt(point), WayAt(point + 1), share);
            return new Pose(
                new Vector3(place.x, land.HeightAt(place.x, place.y) + HeightAboveLand - DepthAt(here), place.y),
                Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)));
        }

        /// <summary>Whether something is back at the beginning although it never went there.</summary>
        internal bool JumpsBetween(double metres, double laterMetres) => !isLoop && metres % Length > laterMetres % Length;

        float DepthAt(float metres) =>
            isLoop ? 0f : DepthOfEnds * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(metres, Length - metres) / LengthOfEnds));

        Vector2 WayAt(int point)
        {
            var last = Points.Length - 1;
            if (isLoop) return (Points[(point + 1) % last] - Points[(point + last - 1) % last]).normalized;
            return (Points[Mathf.Min(point + 1, last)] - Points[Mathf.Max(point - 1, 0)]).normalized;
        }

        List<Vector2> RoundedOff()
        {
            const int PiecesOfCorner = 12;
            var way = new List<Vector2>();
            for (var i = 0; i < corners.Length; i++)
            {
                if (!isLoop && (i == 0 || i == corners.Length - 1))
                {
                    way.Add(corners[i]);
                    continue;
                }
                var back = (corners[(i + corners.Length - 1) % corners.Length] - corners[i]).normalized;
                var on = (corners[(i + 1) % corners.Length] - corners[i]).normalized;
                var half = Vector2.Angle(back, on) / 2f * Mathf.Deg2Rad;
                var middle = corners[i] + (back + on).normalized * (radius / Mathf.Sin(half));
                var from = corners[i] + back * (radius / Mathf.Tan(half)) - middle;
                var turn = Vector2.SignedAngle(from, corners[i] + on * (radius / Mathf.Tan(half)) - middle);
                for (var piece = 0; piece <= PiecesOfCorner; piece++) way.Add(middle + (Vector2)(Quaternion.Euler(0f, 0f, turn * piece / PiecesOfCorner) * from));
            }
            if (isLoop) way.Add(way[0]);
            return way;
        }

        static Vector2[] Spread(List<Vector2> way)
        {
            var length = 0f;
            for (var i = 1; i < way.Count; i++) length += Vector2.Distance(way[i - 1], way[i]);
            var spread = new Vector2[Mathf.RoundToInt(length / MetresBetweenPoints) + 1];
            var (piece, passed) = (1, 0f);
            for (var i = 0; i < spread.Length; i++)
            {
                var metres = length * i / (spread.Length - 1);
                while (piece < way.Count - 1 && passed + Vector2.Distance(way[piece - 1], way[piece]) < metres) passed += Vector2.Distance(way[piece - 1], way[piece++]);
                spread[i] = Vector2.MoveTowards(way[piece - 1], way[piece], metres - passed);
            }
            return spread;
        }
    }
}
