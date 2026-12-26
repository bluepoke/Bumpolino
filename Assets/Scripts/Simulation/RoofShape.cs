using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>The walls and the top of one Roof of a Track, and the mountain above it if it is a tunnel.</summary>
    public sealed class RoofShape : TrackShape
    {
        // m that the edge above either entrance stands out over the top.
        const float EdgeHeight = 0.5f;
        const float EdgeWidth = 0.5f;

        // m from the middle of the road, so far that the cutting has ended, and m on the way there in which the mountain meets the land.
        const int HalfWidthOfMountain = 28;
        const float MetresToMeetLand = 5f;

        // m that the cliffs at the ends jut out at the most and that their edges are rounded off.
        const float LongestJut = 4f;
        const float MetresPerJut = 3.5f;
        const float RoundedOff = 1.3f;

        // Hides the seam.
        const float BelowLand = 0.08f;

        readonly Track track;
        readonly float height;

        /// <summary>Corners of triangles. What can be seen from the road beneath.</summary>
        public readonly List<int> Inside = new List<int>();

        /// <summary>Corners of triangles. What hides the road from above.</summary>
        public readonly List<int> Outside = new List<int>();

        /// <summary>Corners of triangles. The mountain above a tunnel, with a cliff at either end.</summary>
        public readonly List<int> Mountain = new List<int>();

        public override IEnumerable<int> Solid => Inside.Concat(Outside).Concat(Mountain);

        public RoofShape(Track track, Roof roof)
        {
            this.track = track;
            height = roof.height;
            var points = Enumerable.Range(0, track.CentreLine.Count).Where(point => track.IsCoveredBy(roof, point)).ToArray();
            if (points.Length < 2) return;
            for (var i = 0; i + 1 < points.Length; i++) AddPiece(points[i], points[i + 1]);
            AddEntrance(points[0], -track.ForwardAt(points[0]));
            AddEntrance(points[points.Length - 1], track.ForwardAt(points[points.Length - 1]));
            if (!roof.isTunnel) return;
            AddSlopes(points);
            AddCliff(points[0], -track.ForwardAt(points[0]));
            AddCliff(points[points.Length - 1], track.ForwardAt(points[points.Length - 1]));
        }

        void AddPiece(int from, int to)
        {
            var inside = track.RoadWidth / 2f;
            var outside = inside + Roof.WallWidth;
            foreach (var side in new[] { -1f, 1f })
            {
                var right = track.RightAt(from) * side;
                AddFace(Inside, -right, At(from, side * inside, height), At(to, side * inside, height), At(from, side * inside, -DepthOfWalls), At(to, side * inside, -DepthOfWalls));
                AddFace(Outside, right, At(from, side * outside, Top), At(to, side * outside, Top), At(from, side * outside, -DepthOfWalls), At(to, side * outside, -DepthOfWalls));
            }
            AddFace(Inside, Vector3.down, At(from, -inside, height), At(to, -inside, height), At(from, inside, height), At(to, inside, height));
            AddFace(Outside, Vector3.up, At(from, -outside, Top), At(to, -outside, Top), At(from, outside, Top), At(to, outside, Top));
        }

        /// <param name="facing">Towards whoever comes in there.</param>
        void AddEntrance(int point, Vector3 facing)
        {
            var inside = track.RoadWidth / 2f;
            var outside = inside + Roof.WallWidth;
            var back = -facing * EdgeWidth;
            foreach (var side in new[] { -1f, 1f })
                AddFace(Outside, facing, At(point, side * inside, height), At(point, side * outside, height), At(point, side * inside, -DepthOfWalls), At(point, side * outside, -DepthOfWalls));
            var (left, right) = (At(point, -outside, Top + EdgeHeight), At(point, outside, Top + EdgeHeight));
            AddFace(Outside, facing, left, right, At(point, -outside, height), At(point, outside, height));
            AddFace(Outside, Vector3.up, left, right, left + back, right + back);
            AddFace(Outside, -facing, left + back, right + back, At(point, -outside, Top) + back, At(point, outside, Top) + back);
            foreach (var (corner, foot, side) in new[] { (left, At(point, -outside, Top), -1f), (right, At(point, outside, Top), 1f) })
                AddFace(Outside, track.RightAt(point) * side, corner, corner + back, foot, foot + back);
        }

        void AddSlopes(int[] points)
        {
            // Shares its corners, so that it looks as smooth as the land around it.
            const int Across = 2 * HalfWidthOfMountain + 1;
            var first = Vertices.Count;
            for (var beside = -HalfWidthOfMountain; beside <= HalfWidthOfMountain; beside++) Vertices.Add(OnEdge(points[0], beside, -track.ForwardAt(points[0])));
            for (var i = 1; i + 1 < points.Length; i++)
                for (var beside = -HalfWidthOfMountain; beside <= HalfWidthOfMountain; beside++) Vertices.Add(OnMountain(points[i], beside));
            var last = points[points.Length - 1];
            for (var beside = -HalfWidthOfMountain; beside <= HalfWidthOfMountain; beside++) Vertices.Add(OnEdge(last, beside, track.ForwardAt(last)));
            for (var row = 0; row + 1 < points.Length; row++)
                for (var column = 0; column + 1 < Across; column++)
                {
                    var corner = first + row * Across + column;
                    Mountain.AddRange(new[] { corner, corner + Across, corner + 1, corner + 1, corner + Across, corner + Across + 1 });
                }
        }

        /// <summary>Down to the cutting that leads to the entrance, or to the edge above that.</summary>
        void AddCliff(int point, Vector3 facing)
        {
            var outside = track.RoadWidth / 2f + Roof.WallWidth;
            for (var beside = -HalfWidthOfMountain; beside < HalfWidthOfMountain; beside++)
            {
                var isAboveRoof = beside >= -outside && beside + 1 <= outside;
                AddFace(Mountain, facing, OnEdge(point, beside, facing), OnEdge(point, beside + 1, facing), Foot(beside, isAboveRoof), Foot(beside + 1, isAboveRoof));
            }

            Vector3 Foot(float beside, bool isAboveRoof)
            {
                var foot = At(point, beside, Top);
                if (isAboveRoof) return foot;
                var edge = OnEdge(point, beside, facing);
                // The mountain can be lower than the cutting near its sides.
                return new Vector3(edge.x, Mathf.Min(edge.y, track.Land.HeightNear(edge.x, edge.z) - DepthOfWalls), edge.z);
            }
        }

        /// <summary>Where the mountain ends in a cliff. Uneven beside the entrance.</summary>
        Vector3 OnEdge(int point, float beside, Vector3 facing)
        {
            var place = OnMountain(point, beside);
            var fromEntrance = Mathf.Abs(beside) - track.RoadWidth / 2f - Roof.WallWidth;
            if (fromEntrance <= 0f) return place;
            var share = Mathf.Clamp01(fromEntrance / 3f);
            place += Vector3.ProjectOnPlane(facing, Vector3.up) * (LongestJut * share * Mathf.PerlinNoise(100f + beside / MetresPerJut, point));
            place.y -= RoundedOff * share;
            return place;
        }

        Vector3 OnMountain(int point, float beside)
        {
            var place = track.PointBeside(point, beside);
            var land = track.Land.HeightNear(place.x, place.z) - BelowLand;
            var share = Mathf.SmoothStep(0f, 1f, (HalfWidthOfMountain - Mathf.Abs(beside)) / MetresToMeetLand);
            // Above the road it covers the Roof even where the mountain is hardly higher.
            var isAboveRoof = Mathf.Abs(beside) < track.RoadWidth / 2f + Roof.WallWidth + 1f;
            var mountain = track.LandHeightAt(place);
            if (isAboveRoof) mountain = Mathf.Max(mountain, At(point, beside, Top).y + BelowLand);
            place.y = Mathf.Lerp(land, mountain, share);
            return place;
        }

        float Top => height + Roof.Thickness;

        Vector3 At(int point, float beside, float above) => track.PointBeside(point, beside) + Vector3.up * above;
    }
}
