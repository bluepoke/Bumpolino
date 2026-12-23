using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Splines;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the road of a Track with its edges and the chequered start line. Follows the curve while it is
    /// being drawn in the editor. Needs three materials: asphalt, white and black.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Track), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RoadSurface : MonoBehaviour
    {
        const int Asphalt = 0;
        const int White = 1;
        const int Black = 2;

        const float HeightAboveGround = 0.04f;
        const float PaintHeight = 0.02f;
        const float EdgeWidth = 0.5f;
        const int ChequersAcross = 10;
        const int ChequerRows = 2;

        Track track;
        Mesh mesh;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>() };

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
            AddBand(triangles[Asphalt], -half, half, 0f);
            AddBand(triangles[White], -half, EdgeWidth - half, PaintHeight);
            AddBand(triangles[White], half - EdgeWidth, half, PaintHeight);
            AddStartLine(half - EdgeWidth);

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = triangles.Length;
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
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

        void AddQuad(List<int> target, int from, int to, float left, float right, float height)
        {
            var first = vertices.Count;
            foreach (var point in new[] { from, to })
                foreach (var side in new[] { left, right })
                    vertices.Add(transform.InverseTransformPoint(
                        track.PointBeside(point, side) + Vector3.up * (HeightAboveGround + height)));
            target.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }
    }
}
