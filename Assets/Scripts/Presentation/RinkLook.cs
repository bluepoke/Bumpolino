using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the bumper car rink: a smooth floor of plates in two tones with a star in the middle, a rubber edge with a barrier on it all around, the
    /// wooden steps for the spectators behind that, and the ground of the funfair outside. Follows the size of its Arena in
    /// the editor.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Arena), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RinkLook : MonoBehaviour
    {
        // All in m.
        const float SizeOfPlates = 3f;
        const float LongestStripe = 1.5f;
        const float WidthOfFunfair = 150f;
        const float DepthOfFunfair = 0.05f;
        const float RadiusOfStar = 6f;
        const float InnerRadiusOfStar = 2.6f;
        const float InnerRadiusOfRing = 6.6f;
        const float OuterRadiusOfRing = 7.2f;

        // Painted on the plates, below everything that lies on them.
        const float HeightOfStar = 0.004f;

        // Any will do that is not wider than the narrowest corner.
        const float ToFindWayOut = 0.5f;

        /// <summary>In the order of the materials of the renderer.</summary>
        enum Part { DarkPlates, LightPlates, Rubber, OneStripe, OtherStripe, Steps, Funfair, Star }

        // How far outwards and how high, from the floor to the outside. Vehicles get as far as the rubber.
        static readonly Vector2[] Rubber = { new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(0.12f, 0.66f), new Vector2(0.4f, 0.72f) };
        static readonly Vector2[] Barrier = { new Vector2(0.4f, 0.72f), new Vector2(0.4f, 0.95f), new Vector2(0.75f, 0.95f), new Vector2(0.75f, HeightOfFirstStep) };
        static readonly Vector2[] Steps =
        {
            new Vector2(0.75f, HeightOfFirstStep), new Vector2(1.8f, HeightOfFirstStep), new Vector2(1.8f, HeightOfSecondStep), new Vector2(2.85f, HeightOfSecondStep), new Vector2(2.85f, 0f)
        };

        internal const float HeightOfFirstStep = 0.3f;
        internal const float HeightOfSecondStep = 0.7f;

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
            var vertices = new List<Vector3>();
            var triangles = System.Enum.GetValues(typeof(Part)).Cast<Part>().Select(_ => new List<int>()).ToArray();
            AddFloor();
            AddStar();
            var stripe = 0;
            for (var i = 0; i < shown.Count; i++)
            {
                var (from, to) = (shown[i], shown[(i + 1) % shown.Count]);
                AddEdge(Part.Rubber, Rubber, from, to);
                AddEdge(Part.Steps, Steps, from, to);
                var stripes = Mathf.CeilToInt(Vector3.Distance(from, to) / LongestStripe);
                for (var part = 0; part < stripes; part++)
                    AddEdge(stripe++ % 2 == 0 ? Part.OneStripe : Part.OtherStripe, Barrier, Vector3.Lerp(from, to, part / (float)stripes), Vector3.Lerp(from, to, (part + 1f) / stripes));
            }
            var (right, away) = (Vector3.right * WidthOfFunfair, Vector3.forward * WidthOfFunfair);
            var below = arena.Middle + Vector3.down * DepthOfFunfair;
            AddQuad(Part.Funfair, below - right - away, below - right + away, below + right + away, below + right - away);

            mesh = new Mesh { name = "Rink", hideFlags = HideFlags.DontSave, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices);
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;

            // Plates like on a chessboard, cut off at the edge.
            void AddFloor()
            {
                var plates = new Vector2Int(Mathf.CeilToInt(arena.Size.x / SizeOfPlates / 2f), Mathf.CeilToInt(arena.Size.y / SizeOfPlates / 2f));
                for (var x = -plates.x; x < plates.x; x++)
                    for (var z = -plates.y; z < plates.y; z++)
                    {
                        var plate = CutOff(new[] { PlateCorner(x, z), PlateCorner(x, z + 1), PlateCorner(x + 1, z + 1), PlateCorner(x + 1, z) });
                        for (var i = 2; i < plate.Count; i++) AddTriangle((x + z) % 2 == 0 ? Part.DarkPlates : Part.LightPlates, plate[0], plate[i - 1], plate[i]);
                    }
            }

            // With a ring around it.
            void AddStar()
            {
                const int Corners = 10;
                const int PartsOfRing = 48;
                for (var i = 0; i < Corners; i++) AddTriangle(Part.Star, arena.Middle + Vector3.up * HeightOfStar, OnStar(i), OnStar(i + 1));
                for (var i = 0; i < PartsOfRing; i++)
                    AddQuad(Part.Star, Around(i, PartsOfRing, InnerRadiusOfRing), Around(i, PartsOfRing, OuterRadiusOfRing), Around(i + 1, PartsOfRing, OuterRadiusOfRing), Around(i + 1, PartsOfRing, InnerRadiusOfRing));

                Vector3 OnStar(int corner) => Around(corner, Corners, corner % 2 == 0 ? RadiusOfStar : InnerRadiusOfStar);
            }

            Vector3 Around(int part, int parts, float radius) =>
                arena.Middle + Quaternion.Euler(0f, 360f * part / parts, 0f) * Vector3.forward * radius + Vector3.up * HeightOfStar;

            Vector3 PlateCorner(int x, int z) => arena.Middle + new Vector3(x, 0f, z) * SizeOfPlates;

            void AddEdge(Part part, IReadOnlyList<Vector2> profile, Vector3 from, Vector3 to)
            {
                for (var i = 1; i < profile.Count; i++) AddQuad(part, Beyond(from, profile[i - 1]), Beyond(from, profile[i]), Beyond(to, profile[i]), Beyond(to, profile[i - 1]));
            }

            // Clockwise as seen from where it can be seen.
            void AddQuad(Part part, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                AddTriangle(part, a, b, c);
                AddTriangle(part, a, c, d);
            }

            void AddTriangle(Part part, Vector3 a, Vector3 b, Vector3 c)
            {
                foreach (var corner in new[] { a, b, c })
                {
                    triangles[(int)part].Add(vertices.Count);
                    vertices.Add(corner);
                }
            }
        }

        /// <summary>What is left of an area inside of the Arena.</summary>
        IReadOnlyList<Vector3> CutOff(IReadOnlyList<Vector3> area)
        {
            for (var i = 0; i < shown.Count; i++)
            {
                var (from, along) = (shown[i], shown[(i + 1) % shown.Count] - shown[i]);
                var left = new List<Vector3>();
                for (var corner = 0; corner < area.Count; corner++)
                {
                    var (a, b) = (area[corner], area[(corner + 1) % area.Count]);
                    var (insideA, insideB) = (Inwards(a), Inwards(b));
                    if (insideA >= 0f) left.Add(a);
                    if (insideA * insideB < 0f) left.Add(Vector3.Lerp(a, b, insideA / (insideA - insideB)));
                }
                area = left;

                float Inwards(Vector3 place) => Vector3.Cross(along, place - from).y;
            }
            return area;
        }

        /// <summary>A place behind the edge.</summary>
        /// <param name="edge">A place at the edge.</param>
        /// <param name="offset">m outwards and up.</param>
        Vector3 Beyond(Vector3 edge, Vector2 offset) => edge + WayOut(arena, edge) * offset.x + Vector3.up * offset.y;

        /// <summary>Away from the Arena, at a place at its edge.</summary>
        internal static Vector3 WayOut(Arena arena, Vector3 edge) => (edge - arena.Inside(edge, ToFindWayOut)).normalized;

        void Clear()
        {
            shown = null;
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
