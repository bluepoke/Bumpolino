using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Water that winds through the land of a Track in a bed of its own. A Track without one has no course. The road
    /// leads over it on planks or, without them, through it in a Ford.
    /// </summary>
    [Serializable]
    public sealed class River
    {
        const float MetresBetweenPoints = 1f;

        // m of land for every m of height at the banks, and how far beside the water the banks are its own.
        const float MetresOfBankPerHeight = 1.6f;
        const float WidthOfBanks = 2f;
        internal const float HeightOfBanks = 0.35f;
        const float MetresToLeadOver = 12f;

        // m that the water reaches beyond the bed where the ground is low, such as in a Ford.
        const float WidthOfShallows = 5f;

        [SerializeField, Tooltip("From the spring on. x and z in the world and in between the height of the water, in m above the Track")] Vector3[] course = { };
        [SerializeField, Min(2f), Tooltip("m")] float width = 8f;
        [SerializeField, Min(0.2f), Tooltip("m from the water down to the middle of the bed")] float depth = 0.9f;

        Vector3[] line;

        public bool IsThere => course.Length > 1;

        /// <summary>The middle of the water, about every metre from the spring on. The height is in m above the Track.</summary>
        public IReadOnlyList<Vector3> Line => line ??= DeriveLine();

        /// <summary>Whether a place is in the water, seen from above.</summary>
        public bool Covers(float x, float z) => IsThere && NearestTo(x, z).distance < width / 2f;

        /// <summary>m above the Track. Below everything away from the water.</summary>
        public float LevelAt(float x, float z)
        {
            if (!IsThere) return float.MinValue;
            var near = NearestTo(x, z);
            return near.distance < width / 2f + WidthOfShallows ? near.level : float.MinValue;
        }

        /// <summary>How far a place is from the middle of the water, how far along the course that is and how high the water is there.</summary>
        public (float distance, float along, float level) NearestTo(float x, float z)
        {
            var nearest = 0;
            var smallest = float.MaxValue;
            for (var i = 0; i < Line.Count; i++)
            {
                var (toX, toZ) = (line[i].x - x, line[i].z - z);
                var distance = toX * toX + toZ * toZ;
                if (distance >= smallest) continue;
                smallest = distance;
                nearest = i;
            }
            return (Mathf.Sqrt(smallest), nearest * MetresBetweenPoints, line[nearest].y);
        }

        /// <summary>Like NearestTo, but with the distance positive on one side and negative on the other.</summary>
        public (float across, float along, float level) CourseAt(float x, float z)
        {
            var (distance, along, level) = NearestTo(x, z);
            var point = Mathf.RoundToInt(along / MetresBetweenPoints);
            var ahead = Line[Mathf.Min(point + 1, Line.Count - 1)] - Line[Mathf.Max(point - 1, 0)];
            var side = Mathf.Sign(ahead.z * (x - Line[point].x) - ahead.x * (z - Line[point].z));
            return (distance * side, along, level);
        }

        /// <summary>The land with a valley for the River, so that it is held by banks everywhere.</summary>
        /// <param name="height">Of the land without it, in m above the Track.</param>
        internal float ShapeLand(float x, float z, float height)
        {
            if (!IsThere) return height;
            var near = NearestTo(x, z);
            var beside = near.distance - width / 2f;
            var held = Mathf.Lerp(Mathf.Max(height, near.level + HeightOfBanks), height, Mathf.SmoothStep(0f, 1f, (beside - WidthOfBanks) / MetresToLeadOver));
            return Mathf.Min(held, HighestAt(near));
        }

        /// <summary>How high the ground may reach without filling up the bed, in m above the Track.</summary>
        float HighestAt((float distance, float along, float level) near)
        {
            var half = width / 2f;
            if (near.distance >= half) return near.level + (near.distance - half) / MetresOfBankPerHeight;
            var share = near.distance / half;
            return near.level - depth * (1f - share * share);
        }

        /// <summary>Has to be called after the course was changed.</summary>
        internal void Refresh() => line = null;

        /// <summary>A smooth curve through all points of the course.</summary>
        Vector3[] DeriveLine()
        {
            var points = new List<Vector3>();
            for (var i = 0; i + 1 < course.Length; i++)
            {
                var (from, to) = (course[i], course[i + 1]);
                var before = i > 0 ? course[i - 1] : 2f * from - to;
                var after = i + 2 < course.Length ? course[i + 2] : 2f * to - from;
                var steps = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(from, to) / MetresBetweenPoints));
                for (var step = 0; step < steps; step++)
                {
                    var t = step / (float)steps;
                    var place = 0.5f * (2f * from + (to - before) * t + (2f * before - 5f * from + 4f * to - after) * (t * t) + (3f * from - before - 3f * to + after) * (t * t * t));
                    // Water never flows up.
                    place.y = Mathf.Lerp(from.y, to.y, t);
                    points.Add(place);
                }
            }
            points.Add(course[^1]);
            return points.ToArray();
        }
    }
}
