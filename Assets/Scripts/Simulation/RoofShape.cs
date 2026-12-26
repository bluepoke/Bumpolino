using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>The walls and the top of one Roof of a Track.</summary>
    public sealed class RoofShape
    {
        const float DepthOfWalls = 2f;

        // m that the edge above either entrance stands out over the top.
        const float EdgeHeight = 0.5f;
        const float EdgeWidth = 0.5f;

        readonly Track track;
        readonly float height;

        public readonly List<Vector3> Vertices = new List<Vector3>();

        /// <summary>Corners of triangles. What can be seen from the road beneath.</summary>
        public readonly List<int> Inside = new List<int>();

        /// <summary>Corners of triangles. What hides the road from above.</summary>
        public readonly List<int> Outside = new List<int>();

        /// <summary>Corners of triangles. All that Vehicles can hit.</summary>
        public IEnumerable<int> Solid => Inside.Concat(Outside);

        public RoofShape(Track track, Roof roof)
        {
            this.track = track;
            height = roof.height;
            var points = Enumerable.Range(0, track.CentreLine.Count).Where(point => track.IsCoveredBy(roof, point)).ToArray();
            if (points.Length < 2) return;
            for (var i = 0; i + 1 < points.Length; i++) AddPiece(points[i], points[i + 1]);
            AddEntrance(points[0], -track.ForwardAt(points[0]));
            AddEntrance(points[points.Length - 1], track.ForwardAt(points[points.Length - 1]));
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

        float Top => height + Roof.Thickness;

        Vector3 At(int point, float beside, float above) => track.PointBeside(point, beside) + Vector3.up * above;

        /// <param name="facing">Roughly where it can be seen from.</param>
        void AddFace(List<int> triangles, Vector3 facing, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var first = Vertices.Count;
            Vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(Vector3.Dot(Vector3.Cross(b - a, c - a), facing) > 0f
                ? new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 }
                : new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }
    }
}
