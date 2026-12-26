using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Spreads the oil over the ground below it, whatever shape that has, and lets it fade before it is gone.</summary>
    [RequireComponent(typeof(OilSlick), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class OilSlickLook : MonoBehaviour
    {
        const int Corners = 32;
        const int Rings = 6;
        const float HeightAboveGround = 0.06f;
        const float SecondsToSpread = 0.35f;
        const float SecondsToFade = 1.5f;

        static readonly int SpreadId = Shader.PropertyToID("_Spread");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");

        OilSlick slick;
        new Renderer renderer;
        MaterialPropertyBlock properties;
        Mesh mesh;
        float spread;

        void Awake()
        {
            slick = GetComponent<OilSlick>();
            renderer = GetComponent<Renderer>();
            properties = new MaterialPropertyBlock();
        }

        void Start() => GetComponent<MeshFilter>().sharedMesh = mesh = Lay();

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            spread = Mathf.MoveTowards(spread, 1f, Time.deltaTime / SecondsToSpread);
            properties.SetFloat(SpreadId, spread);
            properties.SetFloat(StrengthId, Mathf.Clamp01(slick.SecondsLeft / SecondsToFade));
            renderer.SetPropertyBlock(properties);
        }

        Mesh Lay()
        {
            var below = Ground.At(transform.position);
            var vertices = new List<Vector3>();
            var places = new List<Vector2>();
            var triangles = new List<int>();
            for (var ring = 0; ring <= Rings; ring++)
                for (var corner = 0; corner < Corners; corner++)
                {
                    var angle = corner * 2f * Mathf.PI / Corners;
                    var place = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring / (float)Rings);
                    places.Add(place);
                    vertices.Add(OnGround(below, new Vector3(place.x, 0f, place.y) * OilSlick.Radius));
                    if (ring == 0) continue;
                    var next = (corner + 1) % Corners;
                    var (outer, outerNext, inner, innerNext) = (ring * Corners + corner, ring * Corners + next, (ring - 1) * Corners + corner, (ring - 1) * Corners + next);
                    triangles.AddRange(new[] { inner, outerNext, outer, inner, innerNext, outerNext });
                }
            var laid = new Mesh { name = "Oil Slick", hideFlags = HideFlags.DontSave };
            laid.SetVertices(vertices);
            laid.SetUVs(0, places);
            laid.SetTriangles(triangles, 0);
            return laid;
        }

        /// <param name="local">Beside the middle of the slick.</param>
        Vector3 OnGround(RaycastHit? below, Vector3 local)
        {
            var place = transform.TransformPoint(local);
            return transform.InverseTransformPoint(Ground.Beside(below, place).point + Vector3.up * HeightAboveGround);
        }
    }
}
