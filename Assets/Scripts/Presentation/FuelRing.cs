using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// A ring on the ground around a Vehicle that shows how full its tank is. It begins at the upper left as seen by
    /// the camera, runs clockwise and follows the shape of the ground.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FuelRing : MonoBehaviour
    {
        /// <summary>m from the middle of a Vehicle of the usual size to the middle of the ring.</summary>
        public const float Radius = 3.1f;

        /// <summary>m</summary>
        public const float Width = 0.75f;

        const int Corners = 48;
        const float HeightAboveGround = 0.1f;
        const float HalfFull = 0.5f;

        static readonly int FuelId = Shader.PropertyToID("_Fuel");
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly Color Enough = new Color(0.43f, 0.84f, 0.38f);
        static readonly Color GettingLess = new Color(1f, 0.8f, 0.25f);
        static readonly Color Low = new Color(1f, 0.3f, 0.24f);
        static readonly Color LowUnlit = new Color(0.45f, 0.1f, 0.1f);

        readonly Vector3[] vertices = new Vector3[2 * (Corners + 1)];
        MaterialPropertyBlock properties;
        new Renderer renderer;
        Mesh mesh;

        /// <summary>The direction from the Vehicle to where the ring begins, along the ground.</summary>
        public static Vector3 Beginning(Camera view) => Quaternion.Euler(0f, view.transform.eulerAngles.y - 45f, 0f) * Vector3.forward;

        void Awake()
        {
            renderer = GetComponent<Renderer>();
            properties = new MaterialPropertyBlock();
            GetComponent<MeshFilter>().sharedMesh = mesh = Flat();
        }

        void OnDestroy() => Destroy(mesh);

        /// <param name="middle">Where the Vehicle is.</param>
        /// <param name="radius">m</param>
        /// <param name="fuel">The share of the tank that is full.</param>
        public void Show(Vector3 middle, Vector3 beginning, float radius, float fuel, bool isLow)
        {
            Lay(middle, beginning, radius);
            properties.SetFloat(FuelId, fuel);
            properties.SetColor(ColourId, isLow ? FuelBlink.IsLit ? Low : LowUnlit : fuel < HalfFull ? GettingLess : Enough);
            renderer.SetPropertyBlock(properties);
        }

        /// <summary>A whole one in any colour, which says nothing about fuel.</summary>
        public void Show(Vector3 middle, Vector3 beginning, float radius, Color colour)
        {
            Lay(middle, beginning, radius);
            properties.SetFloat(FuelId, 1f);
            properties.SetColor(ColourId, colour);
            renderer.SetPropertyBlock(properties);
        }

        void Lay(Vector3 middle, Vector3 beginning, float radius)
        {
            transform.SetPositionAndRotation(middle, Quaternion.identity);
            var below = Ground.At(middle);
            for (var corner = 0; corner <= Corners; corner++)
            {
                var outwards = Quaternion.Euler(0f, corner * 360f / Corners, 0f) * beginning;
                var place = middle + outwards * radius;
                var (ground, up) = Ground.Beside(below, place);
                var half = Vector3.ProjectOnPlane(outwards, up).normalized * (Width / 2f);
                var above = ground - middle + up * HeightAboveGround;
                vertices[2 * corner] = above - half;
                vertices[2 * corner + 1] = above + half;
            }
            mesh.SetVertices(vertices);
            mesh.RecalculateBounds();
        }

        /// <summary>Still without a shape. In its material, u is the share of the way round and v leads from the inside to the outside.</summary>
        Mesh Flat()
        {
            var places = new List<Vector2>();
            var triangles = new List<int>();
            for (var corner = 0; corner <= Corners; corner++)
            {
                places.Add(new Vector2(corner / (float)Corners, 0f));
                places.Add(new Vector2(corner / (float)Corners, 1f));
                if (corner == Corners) continue;
                var first = 2 * corner;
                triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
            var flat = new Mesh { name = "Fuel Ring", hideFlags = HideFlags.DontSave };
            flat.MarkDynamic();
            flat.SetVertices(vertices);
            flat.SetUVs(0, places);
            flat.SetTriangles(triangles, 0);
            return flat;
        }
    }
}
