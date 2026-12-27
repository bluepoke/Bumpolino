using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the rails along the Route that a tram drives on. Needs two materials: steel and the groove beside it.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class TramRails : TrackLook
    {
        // m
        const float HalfGauge = 0.72f;
        const float RailWidth = 0.13f;
        const float GrooveWidth = 0.3f;
        const float HeightOfGroove = 0.11f;
        const float HeightOfRail = 0.115f;

        [SerializeField] MovingObstacle tram;

        protected override void Build()
        {
            if (!tram || tram.RouteNumber == 0) return;
            // The tram itself may not know its Track yet.
            var route = Track.Routes[tram.RouteNumber - 1];
            var pieces = Mathf.CeilToInt(route.Length);
            var vertices = new List<Vector3>();
            var (steel, grooves) = (new List<int>(), new List<int>());
            foreach (var rail in new[] { -HalfGauge, HalfGauge })
            {
                AddBand(grooves, rail, GrooveWidth, HeightOfGroove);
                AddBand(steel, rail, RailWidth, HeightOfRail);
            }
            Show(GetComponent<MeshFilter>(), "Rails", vertices, steel, grooves);

            void AddBand(List<int> target, float beside, float width, float height)
            {
                for (var i = 0; i < pieces; i++)
                {
                    var first = vertices.Count;
                    foreach (var metres in new[] { i, i + 1 })
                    {
                        var pose = Track.PoseAlong(route, route.Length * metres / pieces);
                        foreach (var edge in new[] { beside - width / 2f, beside + width / 2f }) vertices.Add(pose.position + pose.right * edge + Vector3.up * height);
                    }
                    target.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
                }
            }
        }
    }
}
