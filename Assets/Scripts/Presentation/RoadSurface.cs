using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the road of a Track with its edges, the chequered start line, a stroke at
    /// the edges for every other Checkpoint, the Pit Lane with its Refuelling Bays and the grass around it. Follows the curve while it is
    /// being drawn in the editor. Needs four materials: asphalt, white, black and grass.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Track), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RoadSurface : MonoBehaviour
    {
        const int Asphalt = 0;
        const int White = 1;
        const int Black = 2;
        const int Grass = 3;

        const float HeightAboveGround = 0.04f;
        const float PaintHeight = 0.02f;
        const float EdgeWidth = 0.5f;
        const float BayLineWidth = 0.2f;
        const float StrokeLength = 1f;
        const int ChequersAcross = 10;
        const int ChequerRows = 2;

        Track track;
        Mesh mesh;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        void OnEnable()
        {
            track = GetComponent<Track>();
            mesh = new Mesh { name = "Road", hideFlags = HideFlags.DontSave };
            GetComponent<MeshFilter>().sharedMesh = mesh;
            Spline.Changed += FollowCurve;
            Build();
        }

        void OnDisable()
        {
            Spline.Changed -= FollowCurve;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        void FollowCurve(Spline changed, int knot, SplineModification modification)
        {
            if (changed != GetComponent<SplineContainer>().Spline) return;
            track.Refresh();
            Build();
        }

        void Build()
        {
            vertices.Clear();
            foreach (var list in triangles) list.Clear();

            var half = track.RoadWidth / 2f;
            AddLand();
            AddBand(triangles[Asphalt], -half, half, 0f);
            AddLeftEdge(half);
            AddPitLane();
            AddRefuellingBays();
            AddBand(triangles[White], half - EdgeWidth, half, PaintHeight);
            AddStartLine(EdgeWidth - half, half - EdgeWidth, PaintHeight);
            // Above the lines of the bays.
            if (track.HasPitLaneAt(0, out var left, out var right)) AddStartLine(left + EdgeWidth, right - EdgeWidth, PaintHeight + 0.01f);
            for (var i = 1; i < track.Checkpoints.Count; i++) AddStrokes(track.Checkpoints[i], half - EdgeWidth, onLeft: !track.HasPitLaneAtCheckpoint(i));

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.subMeshCount = triangles.Length;
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void AddLand()
        {
            var first = vertices.Count;
            foreach (var vertex in track.Land.Vertices) vertices.Add(transform.InverseTransformPoint(vertex));
            foreach (var index in track.Land.Triangles) triangles[Grass].Add(first + index);
        }

        void AddBand(List<int> target, float left, float right, float height)
        {
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++) AddQuad(target, i, (i + 1) % count, left, right, height);
        }

        /// <summary>Open where the Pit Lane leads off and comes back.</summary>
        void AddLeftEdge(float half)
        {
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
                if (IsLeftEdgeClosedBetween(i, (i + 1) % count)) AddQuad(triangles[White], i, (i + 1) % count, -half, EdgeWidth - half, PaintHeight);
        }

        bool IsLeftEdgeClosedBetween(int point, int next)
        {
            var isBesideLane = track.HasPitLaneAt(point, out _, out _) || track.HasPitLaneAt(next, out _, out _);
            return !isBesideLane || IsWalledOffAt(point) || IsWalledOffAt(next);
        }

        /// <summary>Whether something separates the Pit Lane from the road there.</summary>
        bool IsWalledOffAt(int point) => track.HasPitLaneAt(point, out _, out var right) && right < -track.RoadWidth / 2f;

        /// <summary>Of the line along the left edge of the Pit Lane, measured across the road. The more it slants, the wider it has to be to look the same.</summary>
        float LaneEdgeWidthAt(int point)
        {
            var count = track.CentreLine.Count;
            var slant = (track.LeftEdgeAt((point + 1) % count) - track.LeftEdgeAt((point + count - 1) % count)) / 2f;
            return EdgeWidth * Mathf.Sqrt(1f + slant * slant);
        }

        void AddPitLane()
        {
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
            {
                var next = (i + 1) % count;
                var isHere = track.HasPitLaneAt(i, out var left, out var right);
                var isNext = track.HasPitLaneAt(next, out var nextLeft, out var nextRight);
                if (!isHere && !isNext) continue;

                AddQuad(triangles[Asphalt], 0f, i, next, left, right, nextLeft, nextRight);
                AddQuad(triangles[White], PaintHeight, i, next, left, left + LaneEdgeWidthAt(i), nextLeft, nextLeft + LaneEdgeWidthAt(next));
                if (IsWalledOffAt(i) && IsWalledOffAt(next))
                    AddQuad(triangles[White], PaintHeight, i, next, right - EdgeWidth, right, nextRight - EdgeWidth, nextRight);
            }
        }

        void AddRefuellingBays()
        {
            const float Half = BayLineWidth / 2f;
            var across = track.RefuellingBaySize.x / 2f;
            var along = track.RefuellingBaySize.y / 2f;
            Pose? last = null;
            foreach (var bay in track.RefuellingBays)
            {
                foreach (var side in new[] { -across, across }) AddPaint(bay, side - Half, side + Half, -along - Half, along + Half);
                AddPaint(bay, -across, across, along - Half, along + Half);
                // Neighbours share the line between them.
                var isFirstOfRow = !(last is { } before) || Vector3.Distance(before.position, bay.position) > 3f * along;
                if (isFirstOfRow) AddPaint(bay, -across, across, -along - Half, Half - along);
                last = bay;
            }
        }

        void AddPaint(Pose place, float left, float right, float back, float front) =>
            AddQuad(triangles[White], PaintHeight, Corner(place, left, back), Corner(place, right, back), Corner(place, left, front), Corner(place, right, front));

        static Vector3 Corner(Pose place, float x, float z) => place.position + place.rotation * new Vector3(x, 0f, z);

        void AddStartLine(float left, float right, float height)
        {
            var size = (right - left) / ChequersAcross;
            for (var row = 0; row < ChequerRows; row++)
                for (var i = 0; i < ChequersAcross; i++)
                    AddQuad(triangles[(row + i) % 2 == 0 ? White : Black], row, row + 1, left + i * size, left + (i + 1) * size, height);
        }

        /// <summary>As wide as the line along the edge, from there towards the middle.</summary>
        void AddStrokes(Checkpoint checkpoint, float half, bool onLeft)
        {
            var right = checkpoint.Right;
            var back = checkpoint.Position - checkpoint.Forward * (EdgeWidth / 2f);
            var front = checkpoint.Position + checkpoint.Forward * (EdgeWidth / 2f);
            foreach (var left in onLeft ? new[] { -half, half - StrokeLength } : new[] { half - StrokeLength })
                AddQuad(triangles[White], PaintHeight, back + right * left, back + right * (left + StrokeLength), front + right * left, front + right * (left + StrokeLength));
        }

        void AddQuad(List<int> target, int from, int to, float left, float right, float height) =>
            AddQuad(target, height, from, to, left, right, left, right);

        void AddQuad(List<int> target, float height, int from, int to, float fromLeft, float fromRight, float toLeft, float toRight) =>
            AddQuad(target, height, track.PointBeside(from, fromLeft), track.PointBeside(from, fromRight), track.PointBeside(to, toLeft), track.PointBeside(to, toRight));

        void AddQuad(List<int> target, float height, params Vector3[] corners)
        {
            var first = vertices.Count;
            foreach (var corner in corners) vertices.Add(transform.InverseTransformPoint(corner + Vector3.up * (HeightAboveGround + height)));
            target.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }
    }
}
