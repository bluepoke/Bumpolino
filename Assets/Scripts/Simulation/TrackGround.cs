using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bumpolino.Simulation
{
    /// <summary>What Vehicles drive on: the road with its Bridges and Roofs and the land around it.</summary>
    [RequireComponent(typeof(Track), typeof(MeshCollider))]
    public sealed class TrackGround : MonoBehaviour
    {
        Mesh mesh;

        void Awake()
        {
            var track = GetComponent<Track>();
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            var half = track.RoadWidth / 2f;
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
            {
                var next = (i + 1) % count;
                // The Pit Lane is a part of it where there is one, together with the grass in between.
                var first = vertices.Count;
                foreach (var corner in new[] { track.PointBeside(i, track.LeftEdgeAt(i)), track.PointBeside(i, half), track.PointBeside(next, track.LeftEdgeAt(next)), track.PointBeside(next, half) })
                    vertices.Add(corner);
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
            var bridges = new BridgeShape(track);
            foreach (var corner in bridges.Solid) triangles.Add(vertices.Count + corner);
            vertices.AddRange(bridges.Vertices);
            foreach (var roof in track.Roofs)
            {
                var shape = new RoofShape(track, roof);
                foreach (var corner in shape.Solid) triangles.Add(vertices.Count + corner);
                vertices.AddRange(shape.Vertices);
            }
            var firstOfLand = vertices.Count;
            vertices.AddRange(track.Land.Vertices);
            foreach (var index in track.Land.Triangles) triangles.Add(firstOfLand + index);
            for (var i = 0; i < vertices.Count; i++) vertices[i] = transform.InverseTransformPoint(vertices[i]);

            mesh = new Mesh { name = "Track Ground", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        void OnDestroy() => Destroy(mesh);
    }
}
