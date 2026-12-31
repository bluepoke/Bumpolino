using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// An open space without a road, enclosed all around so that nobody can leave it. Everything else is derived from its size:
    /// the ground, the walls, where Vehicles start and what the cameras show. For Autoball there is a Goal at each of the
    /// short sides, which Vehicles can drive into as well.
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

        [SerializeField, Tooltip("m from post to post, up to the bar and from the line to the back. None if the width is 0. They are on the left and on the right")] Vector3 goals;

        Vector3[] outline;

        /// <summary>m from edge to edge, to the right and away from the camera.</summary>
        public Vector2 Size => size;

        public Vector3 Middle => transform.position;

        /// <summary>m from post to post, up to the bar and from the line to the back. The width is 0 if there are no Goals.</summary>
        public Vector3 Goals => goals;

        bool HasGoals => goals.x > 0f;

        float Radius => Mathf.Min(cornerRadius, Mathf.Min(size.x, size.y) / 2f);

        /// <summary>The corners of the edge on the ground, once around. A round one has many.</summary>
        public IReadOnlyList<Vector3> Outline => outline ??= DeriveOutline();

        void Awake()
        {
            outline = null;
            var ground = AddBox("Ground", Middle + Vector3.down * (DepthOfGround / 2f), Quaternion.identity, new Vector3(size.x + 2f * (ThicknessOfWalls + (HasGoals ? goals.z : 0f)), DepthOfGround, size.y + 2f * ThicknessOfWalls));
            ground.AddComponent<TrackSurface>().Belong(this);
            for (var i = 0; i < Outline.Count; i++)
            {
                var (from, to) = (Outline[i], Outline[(i + 1) % Outline.Count]);
                if (IsGoalBetween(from, to)) AddWallWithGoal(from, to);
                else AddWall(from, to, 0f, HeightOfWalls);
            }
        }

        /// <param name="lower">m above the ground.</param>
        /// <param name="upper">m above the ground.</param>
        void AddWall(Vector3 from, Vector3 to, float lower, float upper)
        {
            if (lower == 0f) lower = -DepthOfGround;
            var along = Quaternion.LookRotation(to - from);
            // They overlap outside, where nobody gets.
            var middle = (from + to) / 2f + along * Vector3.left * (ThicknessOfWalls / 2f) + Vector3.up * ((lower + upper) / 2f);
            AddBox("Wall", middle, along, new Vector3(ThicknessOfWalls, upper - lower, Vector3.Distance(from, to))).GetComponent<Collider>().sharedMaterial = edge;
        }

        /// <summary>Whether there is a Goal in this part of the edge. Only the straight ones at the short sides are that long.</summary>
        public bool IsGoalBetween(Vector3 from, Vector3 to) => HasGoals && Mathf.Abs(from.x - to.x) < 0.01f && Vector3.Distance(from, to) > goals.x;

        /// <summary>Leaves the Goal open, which has walls and a roof of its own.</summary>
        void AddWallWithGoal(Vector3 from, Vector3 to)
        {
            var along = (to - from).normalized;
            var middle = new Vector3(from.x, Middle.y, Middle.z);
            var (post, otherPost) = (middle - along * (goals.x / 2f), middle + along * (goals.x / 2f));
            var outwards = Vector3.right * (Mathf.Sign(from.x - Middle.x) * goals.z);
            AddWall(from, post, 0f, HeightOfWalls);
            AddWall(otherPost, to, 0f, HeightOfWalls);
            AddWall(post, otherPost, goals.y, HeightOfWalls);
            AddWall(post, post + outwards, 0f, goals.y);
            AddWall(post + outwards, otherPost + outwards, 0f, goals.y);
            AddWall(otherPost + outwards, otherPost, 0f, goals.y);
            AddBox("Roof", middle + outwards / 2f + Vector3.up * (goals.y + ThicknessOfWalls / 2f), Quaternion.identity, new Vector3(goals.z + 2f * ThicknessOfWalls, ThicknessOfWalls, goals.x + 2f * ThicknessOfWalls));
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

        /// <summary>The middle of a Goal on its line, on the ground.</summary>
        /// <param name="side">-1 for the left one, 1 for the right one.</param>
        public Vector3 MiddleOfGoal(int side) => Middle + Vector3.right * (side * size.x / 2f);

        /// <summary>In which Goal something round is as a whole.</summary>
        /// <param name="radius">m. 0 if its middle is enough.</param>
        /// <returns>-1 for the left one, 1 for the right one, 0 for none.</returns>
        public int GoalAround(Vector3 place, float radius)
        {
            var offset = place - Middle;
            var isBehindLine = HasGoals && Mathf.Abs(offset.x) >= size.x / 2f + radius && Mathf.Abs(offset.x) <= size.x / 2f + goals.z;
            return isBehindLine && Mathf.Abs(offset.z) <= goals.x / 2f && offset.y <= goals.y ? (int)Mathf.Sign(offset.x) : 0;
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
        public override bool IsLost(Vector3 place) => RoomAt(place) < 0f && GoalAround(place, 0f) == 0 || Middle.y - place.y > DeepestWayBack;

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
