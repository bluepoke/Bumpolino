using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Splines;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the Bridges of a Track, apart from the road on them. Needs three materials: one for the walls and two for
    /// the stripes of the parapets. Marks where they are on the screen, so that hidden Vehicles can show through there.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BridgeLook : MonoBehaviour
    {
        // m. Just above the road and the paint on it.
        const float MarkAboveDeck = 0.08f;

        [SerializeField] Track track;
        [SerializeField, Tooltip("Gets the same shape. Its material marks the screen and shows nothing")] MeshFilter mark;

        Mesh mesh;
        Mesh meshOfMark;

        void OnEnable()
        {
            mesh = new Mesh { name = "Bridges", hideFlags = HideFlags.DontSave };
            meshOfMark = new Mesh { name = "Mark of Bridges", hideFlags = HideFlags.DontSave };
            GetComponent<MeshFilter>().sharedMesh = mesh;
            mark.sharedMesh = meshOfMark;
            Spline.Changed += FollowCurve;
            Build();
        }

        void OnDisable()
        {
            Spline.Changed -= FollowCurve;
            Remove(mesh);
            Remove(meshOfMark);
        }

        void FollowCurve(Spline changed, int knot, SplineModification modification)
        {
            if (!track || changed != track.GetComponent<SplineContainer>().Spline) return;
            track.Refresh();
            Build();
        }

        void Build()
        {
            // It has just been placed in a scene.
            if (!track) return;
            var shape = new BridgeShape(track);
            var vertices = shape.Vertices.Select(transform.InverseTransformPoint).ToArray();
            Fill(mesh, vertices, shape.Walls.ToArray(), shape.Parapets[0].ToArray(), shape.Parapets[1].ToArray());

            foreach (var corner in shape.Deck) vertices[corner] = transform.InverseTransformPoint(shape.Vertices[corner] + Vector3.up * MarkAboveDeck);
            Fill(meshOfMark, vertices, shape.Walls.Concat(shape.Parapets[0]).Concat(shape.Parapets[1]).Concat(shape.Deck).ToArray());
        }

        static void Fill(Mesh target, Vector3[] vertices, params int[][] triangles)
        {
            target.Clear();
            target.SetVertices(vertices);
            target.subMeshCount = triangles.Length;
            for (var i = 0; i < triangles.Length; i++) target.SetTriangles(triangles[i], i);
            target.RecalculateNormals();
            target.RecalculateBounds();
        }

        static void Remove(Object thing)
        {
            if (Application.isPlaying) Destroy(thing);
            else DestroyImmediate(thing);
        }
    }
}
