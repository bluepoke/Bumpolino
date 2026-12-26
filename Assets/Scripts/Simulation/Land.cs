using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A grid of ground around a Track. Under the road it keeps just below it, beside it it leads over gently to
    /// the shape of the land. Beneath a Bridge or a Pier it stays where it is, as long as it is low enough, and beside a Roof it
    /// comes up to the walls. A tunnel lies in a cutting, because its Roof brings the mountain above along.
    /// </summary>
    public sealed class Land
    {
        // The middle and size of the ground, in m. Far bigger than the Track, so that its end is hardly ever seen.
        static readonly Vector2 Middle = new Vector2(-2f, 1f);
        static readonly Vector2Int Size = new Vector2Int(338, 234);

        // Hides the land under the road without leaving a gap that shows.
        const float BelowRoad = 0.06f;
        const float MetresToLeadOver = 19f;

        // m beside the edge, so that the grass does not rise over it.
        const float LevelWithRoad = 0.5f;

        // m that a ramp has risen when it no longer matters how the land lies between its walls.
        const float HiddenUnderRamp = 2f;

        // m beside the edge, within the walls of a Roof. The land rises behind it.
        const float BesideCoveredRoad = Roof.WallWidth - 0.15f;

        // m beside the edge and down from a Pier, so that nothing shows between the planks.
        const float BesidePier = 0.5f;
        const float BelowPier = 0.4f;

        const int PiecesBetweenRoughChecks = 8;

        // m beside the edge where the bed of a River begins that the road leads through, and until it is as deep as elsewhere.
        const float MetresToRiverbed = 5f;

        public readonly Vector3[] Vertices;
        public readonly int[] Triangles;

        Land(Vector3[] vertices, int[] triangles)
        {
            Vertices = vertices;
            Triangles = triangles;
        }

        public static Land Around(Track track)
        {
            var road = PiecesOf(track);
            var across = Size.x + 1;
            var vertices = new Vector3[across * (Size.y + 1)];
            for (var row = 0; row <= Size.y; row++)
                for (var column = 0; column <= Size.x; column++)
                {
                    var place = new Vector3(Middle.x - Size.x / 2f + column, 0f, Middle.y - Size.y / 2f + row);
                    place.y = track.LandHeightAt(place);
                    vertices[row * across + column] = place;
                }

            // Other threads must not ask for them.
            var level = track.transform.position.y;
            if (track.River.IsThere) _ = track.River.Line;

            // By far the most work, but every place is on its own.
            Parallel.For(0, vertices.Length, i =>
            {
                var (height, metresFromRoad) = LeadOverToRoad(road, vertices[i]);
                // The road pulls the land beside it up or down. Neither may fill up the River nor let it run out.
                var shaped = level + track.River.ShapeLand(vertices[i].x, vertices[i].z, height - level);
                vertices[i].y = Mathf.Lerp(height, shaped, Mathf.SmoothStep(0f, 1f, (metresFromRoad - LevelWithRoad) / MetresToRiverbed));
            });

            var triangles = new int[Size.x * Size.y * 6];
            var next = 0;
            for (var row = 0; row < Size.y; row++)
                for (var column = 0; column < Size.x; column++)
                {
                    var corner = row * across + column;
                    foreach (var offset in new[] { 0, across, 1, 1, across, across + 1 }) triangles[next++] = corner + offset;
                }
            return new Land(vertices, triangles);
        }

        /// <summary>Of the corner of the grid that is nearest to a place.</summary>
        public float HeightNear(float x, float z)
        {
            var column = Mathf.Clamp(Mathf.RoundToInt(x - Middle.x + Size.x / 2f), 0, Size.x);
            var row = Mathf.Clamp(Mathf.RoundToInt(z - Middle.y + Size.y / 2f), 0, Size.y);
            return Vertices[row * (Size.x + 1) + column].y;
        }

        /// <summary>Anywhere between the corners of the grid.</summary>
        public float HeightAt(float x, float z)
        {
            var (column, row) = (Mathf.Clamp(x - Middle.x + Size.x / 2f, 0f, Size.x - 0.001f), Mathf.Clamp(z - Middle.y + Size.y / 2f, 0f, Size.y - 0.001f));
            var corner = (int)row * (Size.x + 1) + (int)column;
            return Mathf.Lerp(
                Mathf.Lerp(Vertices[corner].y, Vertices[corner + 1].y, column % 1f),
                Mathf.Lerp(Vertices[corner + Size.x + 1].y, Vertices[corner + Size.x + 2].y, column % 1f), row % 1f);
        }

        /// <summary>One metre of road, seen from above.</summary>
        struct Piece
        {
            public Vector2 From, Way, Right;
            public float WayLength, Height, Climb;

            // m from the middle of the road, negative to the left. The Pit Lane belongs to it.
            public float LeftEdge, RightEdge;

            // The walls beside it hold back the land. Not in a tunnel.
            public bool HasLandUpToWalls;

            // Stands on posts and leaves the land alone.
            public bool IsPlanked;

            // m that the road rises for every m to the right, and by how much that changes until the next piece.
            public float Lean, LeanChange;
        }

        static Piece[] PiecesOf(Track track)
        {
            var line = track.CentreLine;
            var pieces = new List<Piece>(line.Count);
            for (var i = 0; i < line.Count; i++)
            {
                var next = (i + 1) % line.Count;
                if (track.RiseAt(i) > HiddenUnderRamp ) continue;
                var way = line[next] - line[i];
                var right = track.RightAt(i);
                var lean = LeanAt(track, i);
                pieces.Add(new Piece
                {
                    LeftEdge = track.LeftEdgeAt(i), RightEdge = track.RoadWidth / 2f, HasLandUpToWalls = track.RoofAt(i) is { isTunnel: false }, IsPlanked = track.IsPlanked(i),
                    From = Level(line[i]), Way = Level(way), WayLength = Level(way).sqrMagnitude,
                    Height = line[i].y - track.RiseAt(i), Climb = way.y - track.RiseAt(next) + track.RiseAt(i),
                    Right = Level(right).normalized, Lean = lean, LeanChange = LeanAt(track, next) - lean
                });
            }
            return pieces.ToArray();
        }

        static float LeanAt(Track track, int point) => track.RightAt(point).y / Level(track.RightAt(point)).magnitude;

        /// <param name="place">On the land as it would be without the road.</param>
        /// <returns>The height there and the m from the edge of the road, as far as it stands on the land.</returns>
        static (float height, float metresFromRoad) LeadOverToRoad(Piece[] road, Vector3 place)
        {
            var land = place.y;
            var spot = Level(place);
            if (!IsNearRoad(road, spot, MetresToLeadOver + PiecesBetweenRoughChecks)) return (land, float.MaxValue);

            // Every metre of road pulls, the nearer the harder, so that there is no step halfway between two parts.
            var nearest = float.MaxValue;
            var heightOfNearest = 0f;
            var nearestCovered = float.MaxValue;
            var heightOfNearestCovered = 0f;
            var highest = float.MaxValue;
            var pulls = 0f;
            var pulled = 0f;
            foreach (var piece in road)
            {
                var share = Mathf.Clamp01(Vector2.Dot(spot - piece.From, piece.Way) / piece.WayLength);
                var offset = spot - piece.From - piece.Way * share;
                var beside = Vector2.Dot(offset, piece.Right);
                var height = piece.Height + piece.Climb * share + Mathf.Clamp(beside, piece.LeftEdge, piece.RightEdge) * (piece.Lean + piece.LeanChange * share);
                // Negative on the road.
                var distance = offset.magnitude - (beside < 0f ? -piece.LeftEdge : piece.RightEdge);
                if (piece.IsPlanked)
                {
                    if (distance < BesidePier) highest = Mathf.Min(highest, height - BelowPier);
                    continue;
                }
                if (piece.HasLandUpToWalls)
                {
                    if (distance < nearestCovered) (nearestCovered, heightOfNearestCovered) = (distance, height);
                    continue;
                }
                if (distance < nearest) (nearest, heightOfNearest) = (distance, height);
                var away = Mathf.Max(0f, distance) + 0.1f;
                var pull = 1f / (away * away * Mathf.Sqrt(away));
                pulls += pull;
                pulled += pull * height;
            }

            if (nearestCovered < BesideCoveredRoad && nearestCovered < nearest) return (heightOfNearestCovered - BelowRoad, 0f);

            // Only a Pier is near.
            if (nearest == float.MaxValue) return (Mathf.Min(land, highest), float.MaxValue);

            var fromRoad = Mathf.Max(0f, nearest);
            // Next to the road only its nearest piece counts. Otherwise the grass could rise above the edge.
            var next = Mathf.Lerp(heightOfNearest, pulled / pulls, Mathf.SmoothStep(0f, 1f, (fromRoad - LevelWithRoad) / LevelWithRoad));
            return (Mathf.Min(highest, Mathf.Lerp(next - BelowRoad, land, Mathf.SmoothStep(0f, 1f, (fromRoad - LevelWithRoad) / MetresToLeadOver))), fromRoad);
        }

        static bool IsNearRoad(Piece[] road, Vector2 spot, float metres)
        {
            for (var i = 0; i < road.Length; i += PiecesBetweenRoughChecks)
            {
                var reach = metres + Mathf.Max(-road[i].LeftEdge, road[i].RightEdge);
                if ((spot - road[i].From).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }

        static Vector2 Level(Vector3 vector) => new Vector2(vector.x, vector.z);
    }
}
