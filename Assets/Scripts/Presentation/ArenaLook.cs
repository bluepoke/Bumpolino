using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows a plain Arena: its ground, a low wall in two colours all around and the land outside. Follows its size in the
    /// editor. Needs four materials: ground, both colours of the wall and land.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Arena), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ArenaLook : MonoBehaviour
    {
        // All in m.
        const float HeightOfWall = 0.9f;
        const float WidthOfWall = 0.7f;
        const float LongestStripe = 3f;
        const float WidthOfLand = 150f;
        const float DepthOfLand = 0.05f;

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
            var middle = arena.Middle;
            var vertices = new List<Vector3>();
            var triangles = Enumerable.Range(0, 4).Select(_ => new List<int>()).ToArray();
            var stripe = 0;
            for (var i = 0; i < shown.Count; i++)
            {
                var (from, to) = (shown[i], shown[(i + 1) % shown.Count]);
                AddTriangle(0, middle, from, to);
                var stripes = Mathf.CeilToInt(Vector3.Distance(from, to) / LongestStripe);
                for (var part = 0; part < stripes; part++) AddWall(1 + stripe++ % 2, Vector3.Lerp(from, to, part / (float)stripes), Vector3.Lerp(from, to, (part + 1f) / stripes));
            }
            var land = middle + Vector3.down * DepthOfLand;
            AddQuad(3, land + new Vector3(-1f, 0f, -1f) * WidthOfLand, land + new Vector3(-1f, 0f, 1f) * WidthOfLand, land + new Vector3(1f, 0f, 1f) * WidthOfLand, land + new Vector3(1f, 0f, -1f) * WidthOfLand);

            mesh = new Mesh { name = "Arena", hideFlags = HideFlags.DontSave, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices.Select(transform.InverseTransformPoint).ToArray());
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;

            void AddWall(int material, Vector3 from, Vector3 to)
            {
                var up = Vector3.up * HeightOfWall;
                var (fromOutside, toOutside) = (Outwards(from), Outwards(to));
                AddQuad(material, from, from + up, to + up, to);
                AddQuad(material, from + up, fromOutside + up, toOutside + up, to + up);
                AddQuad(material, fromOutside + up, fromOutside, toOutside, toOutside + up);
            }

            Vector3 Outwards(Vector3 place) => place - (arena.Inside(place, WidthOfWall) - place).normalized * WidthOfWall;

            // Clockwise as seen from where it can be seen.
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
