using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows a plain Arena with two Goals: its ground with a few lines, low boards all around, the Goals in the colours of their
    /// Teams and the land outside. Follows its size in the editor. Needs six materials: ground, boards, lines, both Goals and land.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Arena), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class StadiumLook : MonoBehaviour
    {
        const int GroundInside = 0;
        const int Boards = 1;
        const int Lines = 2;
        const int LeftGoal = 3;
        const int RightGoal = 4;
        const int Land = 5;

        // All in m.
        const float HeightOfBoards = 0.9f;
        const float WidthOfBoards = 0.6f;
        const float WidthOfLand = 150f;
        const float DepthOfLand = 0.05f;
        const float HeightOfLines = 0.02f;
        const float WidthOfLines = 0.4f;
        const float RadiusOfCircle = 8f;
        const float WidthOfPosts = 0.6f;
        const int CornersOfCircle = 48;

        readonly List<Vector3> vertices = new List<Vector3>();
        List<int>[] triangles;
        Arena arena;
        IReadOnlyList<Vector3> shown;
        Mesh mesh;

        void OnEnable()
        {
            arena = GetComponent<Arena>();
            Build();
        }

        void OnDisable() => Clear();

        void Update()
        {
            // It has another one as soon as its size has changed.
            if (shown != arena.Outline) Build();
        }

        void Build()
        {
            Clear();
            shown = arena.Outline;
            vertices.Clear();
            triangles = Enumerable.Range(0, 6).Select(_ => new List<int>()).ToArray();
            var middle = arena.Middle;
            for (var i = 0; i < shown.Count; i++)
            {
                var (from, to) = (shown[i], shown[(i + 1) % shown.Count]);
                AddTriangle(GroundInside, middle, from, to);
                if (Mathf.Abs(from.x - to.x) > 0.01f || Vector3.Distance(from, to) < arena.Goals.x)
                {
                    AddBoard(Boards, from, to, HeightOfBoards);
                    continue;
                }
                var half = (to - from).normalized * (arena.Goals.x / 2f);
                var side = (int)Mathf.Sign(from.x - middle.x);
                AddBoard(Boards, from, arena.MiddleOfGoal(side) - half, HeightOfBoards);
                AddBoard(Boards, arena.MiddleOfGoal(side) + half, to, HeightOfBoards);
                AddGoal(side, half);
            }
            AddLine(middle + Vector3.back * (arena.Size.y / 2f), middle + Vector3.forward * (arena.Size.y / 2f));
            for (var i = 0; i < CornersOfCircle; i++) AddLine(OnCircle(i), OnCircle(i + 1));
            var land = middle + Vector3.down * DepthOfLand;
            AddQuad(Land, land + new Vector3(-1f, 0f, -1f) * WidthOfLand, land + new Vector3(-1f, 0f, 1f) * WidthOfLand, land + new Vector3(1f, 0f, 1f) * WidthOfLand, land + new Vector3(1f, 0f, -1f) * WidthOfLand);

            mesh = new Mesh { name = "Stadium", hideFlags = HideFlags.DontSave, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices.Select(transform.InverseTransformPoint).ToArray());
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;

            Vector3 OnCircle(int corner) => middle + Quaternion.Euler(0f, corner * 360f / CornersOfCircle, 0f) * Vector3.forward * RadiusOfCircle;
        }

        /// <param name="half">From the middle of the line to a post.</param>
        void AddGoal(int side, Vector3 half)
        {
            var kind = side < 0 ? LeftGoal : RightGoal;
            var middle = arena.MiddleOfGoal(side);
            var back = Vector3.right * (side * arena.Goals.z);
            var up = Vector3.up * arena.Goals.y;
            AddQuad(GroundInside, middle - half, middle - half + back, middle + half + back, middle + half);
            AddLine(middle - half, middle + half);
            AddBoard(kind, middle - half, middle - half + back, HeightOfBoards);
            AddBoard(kind, middle - half + back, middle + half + back, HeightOfBoards);
            AddBoard(kind, middle + half + back, middle + half, HeightOfBoards);
            var inside = half.normalized * (WidthOfPosts / 2f);
            var width = Vector3.one * WidthOfPosts;
            foreach (var post in new[] { middle - half - inside, middle + half + inside }) AddBox(kind, post + up / 2f, width + up);
            foreach (var bar in new[] { middle + up, middle + up + back }) AddBox(kind, bar, width + new Vector3(0f, 0f, arena.Goals.x + 2f * WidthOfPosts));
        }

        /// <summary>Seen from the inside to the outside: its front, its upper edge and its back.</summary>
        void AddBoard(int material, Vector3 from, Vector3 to, float height)
        {
            var up = Vector3.up * height;
            var outwards = Quaternion.LookRotation(to - from) * Vector3.left * WidthOfBoards;
            AddQuad(material, from, from + up, to + up, to);
            AddQuad(material, from + up, from + outwards + up, to + outwards + up, to + up);
            AddQuad(material, from + outwards + up, from + outwards, to + outwards, to + outwards + up);
        }

        void AddLine(Vector3 from, Vector3 to)
        {
            var beside = Vector3.Cross(Vector3.up, (to - from).normalized) * (WidthOfLines / 2f);
            var up = Vector3.up * HeightOfLines;
            AddQuad(Lines, from - beside + up, to - beside + up, to + beside + up, from + beside + up);
        }

        void AddBox(int material, Vector3 middle, Vector3 size)
        {
            foreach (var way in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var towards = Quaternion.LookRotation(way);
                var (right, up) = (Vector3.Scale(towards * Vector3.right, size / 2f), Vector3.Scale(towards * Vector3.up, size / 2f));
                var front = middle + Vector3.Scale(way, size / 2f);
                AddQuad(material, front - right - up, front + right - up, front + right + up, front - right + up);
            }
        }

        /// <summary>Clockwise as seen from where it can be seen.</summary>
        void AddQuad(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTriangle(material, a, b, c);
            AddTriangle(material, a, c, d);
        }

        void AddTriangle(int material, Vector3 a, Vector3 b, Vector3 c)
        {
            foreach (var corner in new[] { a, b, c })
            {
                triangles[material].Add(vertices.Count);
                vertices.Add(corner);
            }
        }

        void Clear()
        {
            shown = null;
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
