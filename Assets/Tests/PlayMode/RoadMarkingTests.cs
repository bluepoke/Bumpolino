using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What is painted on the road of the race circuit, seen from above.</summary>
    public class RoadMarkingTests
    {
        Track track;
        MeshCollider road;
        Material[] materials;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            var surface = track.GetComponent<RoadSurface>();
            materials = surface.GetComponent<MeshRenderer>().sharedMaterials;
            road = surface.gameObject.AddComponent<MeshCollider>();
            road.sharedMesh = surface.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void A_stroke_reaches_into_the_road_from_the_edges_at_every_Checkpoint()
        {
            // The first one is the chequered start line.
            foreach (var checkpoint in track.Checkpoints.Skip(1))
            {
                var right = checkpoint.Right;
                foreach (var side in new[] { -1f, 1f })
                {
                    if (side < 0f && track.HasPitLaneAt(track.NearestPoint(checkpoint.Position), out _, out _))
                    {
                        Assert.That(PaintAt(checkpoint.Position - right * 5.5f), Is.EqualTo("Asphalt"), "the road has no edge beside the Pit Lane");
                        continue;
                    }
                    Assert.That(PaintAt(checkpoint.Position + right * (side * 5.5f)), Is.EqualTo("White"), $"at {checkpoint.Position}");
                    Assert.That(PaintAt(checkpoint.Position + right * (side * 4.5f)), Is.EqualTo("Asphalt"), "only slightly into the road");
                    foreach (var along in new[] { -1f, 1f })
                        Assert.That(PaintAt(checkpoint.Position + right * (side * 5.5f) + checkpoint.Forward * along), Is.EqualTo("Asphalt"), "a narrow stroke");
                }
                Assert.That(PaintAt(checkpoint.Position), Is.EqualTo("Asphalt"), "the middle stays free");
            }
        }

        [Test]
        public void The_finish_line_goes_on_through_the_Pit_Lane()
        {
            Assert.That(track.HasPitLaneAt(0, out var left, out var right), Is.True);
            for (var metres = left + 0.7f; metres < right - 0.6f; metres += 0.2f)
                Assert.That(PaintAt(track.PointBeside(0, metres) + track.ForwardAt(0) * 0.5f), Is.EqualTo("White").Or.EqualTo("Rubber"), $"{metres} m beside the middle");
        }

        [Test]
        public void The_edge_leads_into_the_Pit_Lane_without_a_bend()
        {
            var edge = Enumerable.Range(0, track.CentreLine.Count).Select(i => track.PointBeside(i, track.LeftEdgeAt(i))).ToArray();
            for (var i = 0; i < edge.Length; i++)
            {
                var (before, after) = (edge[(i + edge.Length - 1) % edge.Length], edge[(i + 1) % edge.Length]);
                Assert.That(Vector3.Angle(edge[i] - before, after - edge[i]), Is.LessThan(20f), $"at point {i}");
            }
        }

        [Test]
        public void No_grass_shows_through_the_road()
        {
            for (var i = 0; i < track.CentreLine.Count; i++)
                for (var metres = -6.25f; metres <= 6.25f; metres += 0.5f)
                    Assert.That(PaintAt(track.PointBeside(i, metres)), Is.Not.EqualTo("Grass"), $"at point {i}, {metres} m beside the middle");
        }

        string PaintAt(Vector3 place)
        {
            Assert.That(road.Raycast(new Ray(place + Vector3.up * 5f, Vector3.down), out var hit, 10f), $"no road at {place}");
            var firstIndex = hit.triangleIndex * 3;
            return materials[Enumerable.Range(0, materials.Length).Last(part => road.sharedMesh.GetSubMesh(part).indexStart <= firstIndex)].name;
        }
    }
}
