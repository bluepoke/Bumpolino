using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>What Vehicles drive on where the Track is not flat: the road and the slopes beside it.</summary>
    [RequireComponent(typeof(Track), typeof(MeshCollider))]
    public sealed class TrackGround : MonoBehaviour
    {
        // m². Smaller quads, where the road lies on the ground, would only trouble the physics.
        const float SmallestQuad = 0.01f;

        Mesh mesh;

        void Awake()
        {
            var track = GetComponent<Track>();
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            void Add(Vector3 fromLeft, Vector3 fromRight, Vector3 toLeft, Vector3 toRight)
            {
                var first = vertices.Count;
                foreach (var corner in new[] { fromLeft, fromRight, toLeft, toRight }) vertices.Add(transform.InverseTransformPoint(corner));
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }

            var half = track.RoadWidth / 2f;
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
            {
                var next = (i + 1) % count;
                Add(track.PointBeside(i, -half), track.PointBeside(i, half), track.PointBeside(next, -half), track.PointBeside(next, half));
            }
            AddVerges(track, Add);

            mesh = new Mesh { name = "Track Ground", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        void OnDestroy() => Destroy(mesh);

        /// <summary>The slopes on both sides, as quads with the corners from left to right, first the nearer two.</summary>
        public static void AddVerges(Track track, Action<Vector3, Vector3, Vector3, Vector3> add)
        {
            var half = track.RoadWidth / 2f;
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
            {
                var next = (i + 1) % count;
                foreach (var side in new[] { -1, 1 })
                {
                    Vector3 near = track.PointBeside(i, side * half), far = track.PointBeside(next, side * half);
                    Vector3 nearFoot = track.VergeFoot(i, side), farFoot = track.VergeFoot(next, side);
                    if (Vector3.Cross(nearFoot - far, farFoot - near).magnitude / 2f < SmallestQuad) continue;
                    if (side < 0) add(nearFoot, near, farFoot, far);
                    else add(near, nearFoot, far, farFoot);
                }
            }
        }
    }
}
