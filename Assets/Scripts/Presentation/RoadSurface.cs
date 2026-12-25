using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the road of a Track with its edges, the chequered start line, a stroke at
    /// both edges for every other Checkpoint, the puddles and the grass around it. Follows the curve while it is
    /// being drawn in the editor. Needs five materials: asphalt, white, black, grass and water.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Track), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RoadSurface : MonoBehaviour
    {
        const int Asphalt = 0;
        const int White = 1;
        const int Black = 2;
        const int Grass = 3;
        const int Water = 4;

        const float HeightAboveGround = 0.04f;
        const float PaintHeight = 0.02f;
        const float WaterHeight = 0.04f;
        const float EdgeWidth = 0.5f;
        const float StrokeLength = 1f;
        const int ChequersAcross = 10;
        const int ChequerRows = 2;
        const int PuddleCorners = 48;
        const int PuddleRings = 5;

        Track track;
        Mesh mesh;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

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
            AddBand(triangles[White], -half, EdgeWidth - half, PaintHeight);
            AddBand(triangles[White], half - EdgeWidth, half, PaintHeight);
            AddStartLine(half - EdgeWidth);
            for (var i = 1; i < track.Checkpoints.Count; i++) AddStrokes(track.Checkpoints[i], half - EdgeWidth);
            foreach (var puddle in track.Puddles) AddPuddle(puddle);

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

        void AddStartLine(float half)
        {
            var size = 2f * half / ChequersAcross;
            for (var row = 0; row < ChequerRows; row++)
                for (var i = 0; i < ChequersAcross; i++)
                    AddQuad(triangles[(row + i) % 2 == 0 ? White : Black], row, row + 1, i * size - half, (i + 1) * size - half, PaintHeight);
        }

        /// <summary>As wide as the line along the edge, from there towards the middle.</summary>
        void AddStrokes(Checkpoint checkpoint, float half)
        {
            var right = checkpoint.Right;
            var back = checkpoint.Position - checkpoint.Forward * (EdgeWidth / 2f);
            var front = checkpoint.Position + checkpoint.Forward * (EdgeWidth / 2f);
            foreach (var left in new[] { -half, half - StrokeLength })
                AddQuad(triangles[White], PaintHeight, back + right * left, back + right * (left + StrokeLength), front + right * left, front + right * (left + StrokeLength));
        }

        /// <summary>Rings around its middle, so that it follows the road up and down.</summary>
        void AddPuddle(Puddle puddle)
        {
            for (var ring = 0; ring < PuddleRings; ring++)
                for (var corner = 0; corner < PuddleCorners; corner++)
                {
                    var (from, to) = (corner * 2f * Mathf.PI / PuddleCorners, (corner + 1) * 2f * Mathf.PI / PuddleCorners);
                    var (inner, outer) = (ring / (float)PuddleRings, (ring + 1) / (float)PuddleRings);
                    AddQuad(triangles[Water], WaterHeight, track.PointIn(puddle, from, inner), track.PointIn(puddle, from, outer),
                        track.PointIn(puddle, to, inner), track.PointIn(puddle, to, outer));
                }
        }

        void AddQuad(List<int> target, int from, int to, float left, float right, float height) =>
            AddQuad(target, height, track.PointBeside(from, left), track.PointBeside(from, right), track.PointBeside(to, left), track.PointBeside(to, right));

        void AddQuad(List<int> target, float height, params Vector3[] corners)
        {
            var first = vertices.Count;
            foreach (var corner in corners) vertices.Add(transform.InverseTransformPoint(corner + Vector3.up * (HeightAboveGround + height)));
            target.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }
    }
}
