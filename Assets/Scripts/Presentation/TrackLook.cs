using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Splines;

namespace Bumpolino.Presentation
{
    /// <summary>Shows something that a Track consists of. Takes shape anew whenever the curve is changed in the editor.</summary>
    [ExecuteAlways]
    public abstract class TrackLook : MonoBehaviour
    {
        [SerializeField] Track track;

        readonly List<Mesh> meshes = new List<Mesh>();

        protected Track Track => track;

        void OnEnable()
        {
            Spline.Changed += FollowCurve;
            Rebuild();
        }

        void OnDisable()
        {
            Spline.Changed -= FollowCurve;
            Clear();
        }

        void FollowCurve(Spline changed, int knot, SplineModification modification)
        {
            if (!track || changed != track.GetComponent<SplineContainer>().Spline) return;
            track.Refresh();
            Rebuild();
        }

        void Rebuild()
        {
            Clear();
            // It has just been placed in a scene if there is none.
            if (track) Build();
        }

        protected abstract void Build();

        /// <summary>Gives something a new shape.</summary>
        /// <param name="vertices">In the world.</param>
        /// <param name="triangles">One list for each material.</param>
        protected void Show(MeshFilter filter, string shape, IEnumerable<Vector3> vertices, params IEnumerable<int>[] triangles)
        {
            var mesh = new Mesh { name = shape, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices.Select(filter.transform.InverseTransformPoint).ToArray());
            mesh.subMeshCount = triangles.Length;
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i].ToArray(), i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            meshes.Add(mesh);
        }

        void Clear()
        {
            foreach (var mesh in meshes)
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            meshes.Clear();
        }
    }
}
