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
        public void No_Checkpoint_is_painted_on_the_road_but_the_finish_line()
        {
            foreach (var checkpoint in track.Checkpoints.Skip(1))
                for (var metres = -5.5f; metres <= 5.5f; metres += 0.5f)
                    Assert.That(PaintAt(checkpoint.Position + checkpoint.Right * metres), Is.EqualTo("Asphalt"), $"at {checkpoint.Position}, {metres} m beside the middle");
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
