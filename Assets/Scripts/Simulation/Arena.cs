using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// An open space without a road, enclosed all around so that nobody can leave it. Everything else is derived from its size:
    /// the ground, the walls, where Vehicles start and what the cameras show.
    /// </summary>
    public sealed class Arena : Venue
    {
        // m. Higher than anything flies, whatever hits it on the way up.
        const float HeightOfWalls = 40f;
        const float ThicknessOfWalls = 4f;
        const float DepthOfGround = 4f;
        const float MetresBetweenCorners = 1.5f;

        const float DeepestWayBack = 3f;

        // m. A hill can stand in it, which is part of the scene.
        const float HighestGround = 3f;

        // m from the middle of a Vehicle to the edge.
        const float RoomAtStart = 3.8f;
        const float RoomAtReset = 3.5f;
        const float RoomToLand = 2.5f;

        // From then on nobody starts at the long sides, because that is too close to the middle.
        const float RatioOfLongish = 1.25f;

        // How far those at the short sides look towards the middle of the long axis. All the way they would drive into each other.
        const float ShareTowardsMiddle = 0.5f;

        // So that a few Vehicles are spread out as well as all of them.
        static readonly int[] OrderAround = { 0, 4, 2, 6, 1, 5, 3, 7 };
        static readonly int[] OrderInRows = { 1, 6, 2, 5, 0, 7, 3, 4 };

        static readonly float[] MetresFromReset = { 5f, 10f, 15f };
        const int WaysFromReset = 8;

        [SerializeField, Tooltip("m from edge to edge, to the right and away from the camera")] Vector2 size = new Vector2(72f, 72f);
        [SerializeField, Min(0f), Tooltip("m. With half of the size or more the Arena is round")] float cornerRadius = 1000f;
        [SerializeField, Tooltip("What the walls are made of. None if they are hard")] PhysicsMaterial edge;

        Vector3[] outline;

        /// <summary>m from edge to edge, to the right and away from the camera.</summary>
        public Vector2 Size => size;

        public Vector3 Middle => transform.position;

        float Radius => Mathf.Min(cornerRadius, Mathf.Min(size.x, size.y) / 2f);

        /// <summary>The corners of the edge on the ground, once around. A round one has many.</summary>
        public IReadOnlyList<Vector3> Outline => outline ??= DeriveOutline();

        void Awake()
        {
            outline = null;
            var ground = AddBox("Ground", Middle + Vector3.down * (DepthOfGround / 2f), Quaternion.identity, new Vector3(size.x + 2f * ThicknessOfWalls, DepthOfGround, size.y + 2f * ThicknessOfWalls));
            ground.AddComponent<TrackSurface>().Belong(this);
            for (var i = 0; i < Outline.Count; i++)
            {
                var (from, to) = (Outline[i], Outline[(i + 1) % Outline.Count]);
                var along = Quaternion.LookRotation(to - from);
                // They overlap outside, where nobody gets.
                var middle = (from + to) / 2f + along * Vector3.left * (ThicknessOfWalls / 2f) + Vector3.up * (HeightOfWalls / 2f - DepthOfGround);
                AddBox("Wall", middle, along, new Vector3(ThicknessOfWalls, HeightOfWalls, Vector3.Distance(from, to))).GetComponent<Collider>().sharedMaterial = edge;
            }
        }

        GameObject AddBox(string what, Vector3 middle, Quaternion rotation, Vector3 dimensions)
        {
            var box = new GameObject(what);
            box.transform.SetParent(transform);
            box.transform.SetPositionAndRotation(middle, rotation);
            box.AddComponent<BoxCollider>().size = dimensions;
            return box;
        }

        // In the Editor, where the size can change at any time.
        void OnValidate() => outline = null;

        /// <summary>m from a place to the edge. Negative outside.</summary>
        public float RoomAt(Vector3 place)
        {
            var beyond = BeyondStraight(place);
            return Radius - new Vector2(Mathf.Max(0f, beyond.x), Mathf.Max(0f, beyond.y)).magnitude - Mathf.Min(0f, Mathf.Max(beyond.x, beyond.y));
        }

        /// <summary>The nearest place that is at least that far from the edge.</summary>
        /// <param name="room">m</param>
        public Vector3 Inside(Vector3 place, float room)
        {
            // Close to the middle one way out leads to another edge.
            for (var attempt = 0; attempt < 4 && RoomAt(place) < room; attempt++) place += WayIn(place) * (room - RoomAt(place));
            return place;
        }

        /// <summary>m past the straight parts of the edges, where the corners begin. Negative before that.</summary>
        Vector2 BeyondStraight(Vector3 place)
        {
            var offset = place - Middle;
            return new Vector2(Mathf.Abs(offset.x) - size.x / 2f + Radius, Mathf.Abs(offset.z) - size.y / 2f + Radius);
        }

        /// <summary>Away from the nearest edge.</summary>
        Vector3 WayIn(Vector3 place)
        {
            var offset = place - Middle;
            var beyond = BeyondStraight(place);
            var outwards = beyond.x > 0f && beyond.y > 0f ? beyond.normalized : beyond.x > beyond.y ? Vector2.right : Vector2.up;
            return new Vector3(-Mathf.Sign(offset.x) * outwards.x, 0f, -Mathf.Sign(offset.z) * outwards.y);
        }

        Vector3[] DeriveOutline()
        {
            var corners = new List<Vector3>();
            var steps = Mathf.Max(1, Mathf.CeilToInt(Radius * Mathf.PI / 2f / MetresBetweenCorners));
            // Clockwise as seen from above.
            for (var quarter = 0; quarter < 4; quarter++)
            {
                var (right, up) = (quarter < 2 ? 1f : -1f, quarter is 0 or 3 ? 1f : -1f);
                var middle = Middle + new Vector3(right * (size.x / 2f - Radius), 0f, up * (size.y / 2f - Radius));
                for (var step = 0; step <= steps; step++)
                {
                    var corner = middle + Quaternion.Euler(0f, 90f * (quarter + step / (float)steps), 0f) * Vector3.forward * Radius;
                    if (corners.Count == 0 || Vector3.Distance(corners[corners.Count - 1], corner) > 0.01f) corners.Add(corner);
                }
            }
            if (Vector3.Distance(corners[0], corners[corners.Count - 1]) < 0.01f) corners.RemoveAt(corners.Count - 1);
            return corners.ToArray();
        }

        /// <summary>
        /// At the edge and facing the middle, all as far from it as possible: evenly around if the Arena is about as long as
        /// it is wide, or else in two rows at the short sides.
        /// </summary>
        /// <param name="number">Counted from 0.</param>
        internal Pose StartPose(int number)
        {
            if (Mathf.Max(size.x, size.y) < RatioOfLongish * Mathf.Min(size.x, size.y))
            {
                // Between the axes, so that nobody hides behind the lower edge of the picture.
                var way = Quaternion.Euler(0f, (OrderAround[number % OrderAround.Length] + 0.5f) * 360f / OrderAround.Length, 0f) * Vector3.forward;
                return Facing(Inside(Middle + way * size.magnitude, RoomAtStart), Middle);
            }
            var place = OrderInRows[number % OrderInRows.Length];
            var inRow = OrderInRows.Length / 2;
            var side = place < inRow ? -1f : 1f;
            var across = (place % inRow + 0.5f) / inRow - 0.5f;
            var isWide = size.x > size.y;
            var beside = isWide ? Vector3.forward * (across * size.y) : Vector3.right * (across * size.x);
            var outwards = (isWide ? Vector3.right * size.x : Vector3.forward * size.y) * (side / 2f);
            return Facing(Inside(Middle + beside + outwards, RoomAtStart), Middle + beside * ShareTowardsMiddle);
        }

        /// <summary>Where a Vehicle may be placed again, the nearest place first. All of them face the middle.</summary>
        internal IEnumerable<Pose> ResetPoses(Vector3 place)
        {
            var nearest = Inside(place, RoomAtReset);
            var around = from metres in MetresFromReset
                from way in Enumerable.Range(0, WaysFromReset)
                let other = nearest + Quaternion.Euler(0f, way * 360f / WaysFromReset, 0f) * Vector3.forward * metres
                where RoomAt(other) >= RoomAtReset
                select other;
            return around.Prepend(nearest).Select(free => Facing(free, Middle));
        }

        /// <summary>On the ground there.</summary>
        Pose Facing(Vector3 place, Vector3 goal)
        {
            var (ground, up) = GroundAt(place);
            var forward = Vector3.ProjectOnPlane(goal - ground, up);
            return new Pose(ground, Quaternion.LookRotation(forward.sqrMagnitude > 0.01f ? forward : Vector3.ProjectOnPlane(Vector3.forward, up), up));
        }

        /// <summary>Level where nothing else is.</summary>
        (Vector3 point, Vector3 up) GroundAt(Vector3 place)
        {
            place.y = Middle.y + HighestGround;
            return Ground.At(place) is { } ground ? (ground.point, ground.normal) : (new Vector3(place.x, Middle.y, place.z), Vector3.up);
        }

        /// <summary>Nobody should ever get out, but whoever does comes back.</summary>
        public override bool IsLost(Vector3 place) => RoomAt(place) < 0f || Middle.y - place.y > DeepestWayBack;

        public override Pose? RandomPlace(float roomToEdge)
        {
            var place = Middle + new Vector3(Random.Range(-size.x, size.x) / 2f, 0f, Random.Range(-size.y, size.y) / 2f);
            if (RoomAt(place) < roomToEdge) return null;
            var (ground, up) = GroundAt(place);
            return new Pose(ground, Quaternion.FromToRotation(Vector3.up, up));
        }

        public override bool CanLandAt(Vector3 place, Vector3 forward) => RoomAt(place) >= RoomToLand;

        // Its length leads away from the camera, and so do the metres, beginning at the lower edge of the picture.
        public override Pose MiddleOf(Puddle puddle)
        {
            var (ground, up) = GroundAt(Middle + new Vector3(puddle.beside, 0f, puddle.metres - size.y / 2f));
            return new Pose(ground, Quaternion.FromToRotation(Vector3.up, up));
        }

        public override Vector3 PointIn(Puddle puddle, float angle, float share)
        {
            var middle = MiddleOf(puddle);
            var edge = puddle.EdgeAt(angle);
            return middle.position + middle.rotation * new Vector3(edge.x, 0f, edge.y) * share;
        }

        public override bool IsPuddleBelow(Vector3 place) => IsInPuddle(GroundAt(place).point);
    }
}
