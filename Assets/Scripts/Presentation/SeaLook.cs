using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the Sea of a Track. Tells its material how deep the water is everywhere, for the colour and the foam at the shore.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SeaLook : TrackLook
    {
        // In m, reaches beyond the land, so that its end is hardly ever seen.
        static readonly RectInt Area = new RectInt(-260, 0, 520, 220);
        const int MetresBetweenCorners = 2;

        // m that the land may rise above the water where there still is some of it, hidden beneath the land.
        const float BeyondShore = 1.5f;

        protected override void Build()
        {
            var vertices = new List<Vector3>();
            var depths = new List<Vector2>();
            var across = Area.width / MetresBetweenCorners + 1;
            var along = Area.height / MetresBetweenCorners + 1;
            for (var row = 0; row < along; row++)
                for (var column = 0; column < across; column++)
                {
                    var place = new Vector3(Area.xMin + column * MetresBetweenCorners, Track.WaterLevel, Area.yMin + row * MetresBetweenCorners);
                    vertices.Add(place);
                    depths.Add(new Vector2(place.y - Track.Land.HeightNear(place.x, place.z), 0f));
                }

            var triangles = new List<int>();
            for (var row = 0; row < along - 1; row++)
                for (var column = 0; column < across - 1; column++)
                {
                    var corner = row * across + column;
                    var deepest = Mathf.Max(depths[corner].x, depths[corner + 1].x, depths[corner + across].x, depths[corner + across + 1].x);
                    if (deepest < -BeyondShore) continue;
                    triangles.AddRange(new[] { corner, corner + across, corner + 1, corner + 1, corner + across, corner + across + 1 });
                }

            var filter = GetComponent<MeshFilter>();
            Show(filter, "Sea", vertices, triangles);
            filter.sharedMesh.SetUVs(0, depths);
        }
    }
}
