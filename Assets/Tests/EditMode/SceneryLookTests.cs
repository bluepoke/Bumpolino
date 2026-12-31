using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>The shapes of everything on the road and beside it.</summary>
    public class SceneryLookTests
    {
        // Lines of sight across a shape in each direction.
        const int Across = 24;

        static IEnumerable<string> Shapes() => Directory.GetFiles("Assets/Meshes", "*.asset").Select(Path.GetFileNameWithoutExtension)
            // They are drawn from both sides, or a hull that is only seen from within is their outline.
            .Where(name => !name.StartsWith("Guide") && !name.StartsWith("Speech") && name != "Exclamation Mark" && name != "Swap Sign");

        bool hitBackfaces;

        [SetUp]
        public void Remember() => hitBackfaces = Physics.queriesHitBackfaces;

        [TearDown]
        public void Restore() => Physics.queriesHitBackfaces = hitBackfaces;

        /// <summary>Only front faces are drawn, so whatever turns its back to the camera is transparent.</summary>
        [Test]
        public void Nothing_is_transparent_from_behind([ValueSource(nameof(Shapes))] string name)
        {
            var parts = AssetDatabase.LoadAllAssetsAtPath($"Assets/Meshes/{name}.asset").OfType<Mesh>().Select(mesh =>
            {
                var part = new GameObject(mesh.name).AddComponent<MeshCollider>();
                // Leaves all triangles as they are.
                part.cookingOptions = MeshColliderCookingOptions.None;
                part.sharedMesh = mesh;
                return part;
            }).ToArray();
            try
            {
                Physics.SyncTransforms();
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                var seen = 0;
                var transparent = 0;
                foreach (var tilt in new[] { 25f, 50f, 75f })
                    for (var heading = 10f; heading < 360f; heading += 45f)
                    {
                        var view = Quaternion.Euler(tilt, heading, 0f);
                        for (var i = 0; i < Across * Across; i++)
                        {
                            var beside = new Vector3((i % Across + 0.5f) / Across * 2f - 1f, (i / Across + 0.5f) / Across * 2f - 1f, -2f);
                            var from = bounds.center + view * beside * bounds.extents.magnitude;
                            if (!See(from, view, true, out var nearest)) continue;
                            seen++;
                            // Thin things have a front on either side, in the same place.
                            if (!See(from, view, false, out var drawn) || drawn > nearest + 0.01f) transparent++;
                        }
                    }
                Assert.That(transparent, Is.LessThanOrEqualTo(seen * 0.02f), $"of {seen} places");
            }
            finally
            {
                foreach (var part in parts) Object.DestroyImmediate(part.gameObject);
            }
        }

        /// <summary>Without one nobody can say how bright it is there, and it flashes through the glow of the picture.</summary>
        [Test]
        public void Every_corner_of_a_shape_has_a_normal()
        {
            foreach (var file in Directory.GetFiles("Assets/Meshes", "*.asset"))
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(file).OfType<Mesh>())
                    Assert.That(mesh.normals.Count(normal => !(normal.sqrMagnitude > 0.5f)), Is.Zero, $"{mesh.name} in {file}");
        }

        static bool See(Vector3 from, Quaternion view, bool alsoBacks, out float distance)
        {
            Physics.queriesHitBackfaces = alsoBacks;
            var isThere = Physics.Raycast(from, view * Vector3.forward, out var hit);
            distance = hit.distance;
            return isThere;
        }
    }
}
