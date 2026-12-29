using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Splines;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A closed circuit along a freely drawn curve. The curve starts at the start and finish line and runs in
    /// the direction of the Race. Everything else is derived from it.
    /// </summary>
    [RequireComponent(typeof(SplineContainer))]
    public sealed class Track : Venue
    {
        internal const float MetresBetweenPoints = 1f;
        const int PointsToSearch = 15;
        const float RacingLineRoomToEdge = 2f;
        const int RacingLineSmoothing = 500;
        const float HeightTolerance = 1f;
        const float DeepestWayBack = 3f;
        const float DeepestToWade = 0.6f;

        // m. Vehicles fly high over a Jump with a Turbo. Another road above or beneath is nearer.
        const float HeightOfCheckpoints = 9f;
        const float DepthOfCheckpoints = 4f;
        const float MetresToSmoothTheRoadOver = 10f;

        // m that the road is beneath the water of a River in a Ford, and how far before and behind it leads down.
        const float DepthOfFords = 0.25f;
        const float MetresToFord = 20f;
        const float MetresToBank = 5f;
        const float MetresBetweenRolls = 36.4f;
        const int SizesOfRolls = 3;
        const float SmallerRollsWeight = 0.5f;
        const float FlatBesideStart = 10f;
        const float MetresToStartRolling = 21f;

        // After a hop.
        const float RoomToLand = 2f;
        const float WidestTurnWhileFlying = 15f;

        [SerializeField, Min(4f), Tooltip("m")] float roadWidth = 13f;
        [SerializeField, Tooltip("Of gravel or earth. It has no painted edges and runs out softly into the land")] bool isUnpaved;
        [SerializeField, Range(0.3f, 1f), Tooltip("Share of their grip that Vehicles have on this Track. 1 on asphalt")] float grip = 1f;
        [SerializeField, Min(3)] int checkpointCount = 20;
        [SerializeField, Min(0f), Tooltip("m from the dips to the crests of the gentle rolls of the land")] float rollingHeight;
        [SerializeField] Mound[] mounds = { };
        [SerializeField] Waves[] waves = { };
        [SerializeField] Jump[] jumps = { };
        [SerializeField] Banking[] bankings = { };
        [SerializeField] Bridge[] bridges = { };
        [SerializeField] Roof[] roofs = { };
        [SerializeField, FormerlySerializedAs("piers"), Tooltip("Where the road leads over a Pier or a Plank Bridge")] Stretch[] planked = { };
        [SerializeField] Sea sea;
        [SerializeField] River river = new River();
        [SerializeField] Puddle[] puddles = { };
        [SerializeField] PitLane pitLane;
        [SerializeField, Tooltip("Ways that moving Obstacles take apart from the road")] Route[] routes = { };

        Vector3[] centreLine;
        float[] rises;
        bool[] isOpenBelow;
        Vector3[] rights;
        Land land;
        (Vector3 middle, Vector3 across)? startLine;
        Vector3[] racingLine;
        Checkpoint[] checkpoints;
        Pose[] refuellingBays;

        public float RoadWidth => roadWidth;

        /// <summary>Whether the road is of gravel or earth instead of asphalt.</summary>
        public bool IsUnpaved => isUnpaved;

        /// <summary>Share of their grip that Vehicles have on this Track.</summary>
        public float Grip => grip;

        /// <summary>The middle of the road, about every metre, from the start line all the way round.</summary>
        public IReadOnlyList<Vector3> CentreLine => centreLine ??= DeriveCentreLine();

        /// <summary>Cuts the corners as far as the road allows. Has as many points as the centre line.</summary>
        public IReadOnlyList<Vector3> RacingLine => racingLine ??= DeriveRacingLine();

        /// <summary>Evenly spread along the road. The first one is the start and finish line.</summary>
        public IReadOnlyList<Checkpoint> Checkpoints => checkpoints ??= DeriveCheckpoints();

        public IReadOnlyList<Puddle> Puddles => puddles;

        public IReadOnlyList<Jump> Jumps => jumps;

        public IReadOnlyList<Route> Routes => routes;

        /// <summary>Upright on the ground and looking along a Route. Counts on after a whole round.</summary>
        public Pose PoseAlong(Route route, double metres) => route.PoseAt(metres, Land);

        public IReadOnlyList<Roof> Roofs => roofs;

        /// <summary>Whether fast Vehicles are in the air behind a Jump at this point of the centre line.</summary>
        public bool IsFlownOver(int point)
        {
            foreach (var jump in jumps)
                if (jump.IsFlownOver(point * MetresBetweenPoints)) return true;
            return false;
        }

        /// <summary>How high the Sea reaches. Below everything without one.</summary>
        public float WaterLevel => sea.IsThere ? transform.position.y - sea.level : float.MinValue;

        public River River => river;

        /// <summary>How high the water reaches at a place, in the River or the Sea. Below everything where there is none.</summary>
        public float WaterLevelAt(Vector3 place) => Mathf.Max(WaterLevel, transform.position.y + river.LevelAt(place.x, place.z));

        /// <summary>Whether the road stands on a Pier or a Plank Bridge from this point of the centre line to the next.</summary>
        public bool IsPlanked(int point)
        {
            foreach (var planks in planked)
                if (planks.Has(point * MetresBetweenPoints) && planks.Has((point + 1) * MetresBetweenPoints)) return true;
            return false;
        }

        /// <summary>Whether there is a Roof above this point of the centre line.</summary>
        public bool IsCovered(int point) => RoofAt(point).HasValue;

        /// <summary>m from the road to the Roof above this point of the centre line. Null if there is none.</summary>
        public float? RoomBeneathRoof(int point) => RoofAt(point)?.height;

        internal Roof? RoofAt(int point)
        {
            foreach (var roof in roofs)
                if (IsCoveredBy(roof, point)) return roof;
            return null;
        }

        internal bool IsCoveredBy(Roof roof, int point) => roof.stretch.Has(point * MetresBetweenPoints);

        /// <summary>The points of the centre line where walls or railings begin and end that nobody gets through from beside the road.</summary>
        internal IEnumerable<(int entrance, int exit)> WalledOffPoints()
        {
            foreach (var roof in roofs) yield return EndsOf(roof.stretch);
            foreach (var planks in planked) yield return EndsOf(planks);
            foreach (var bridge in bridges) yield return EndsOf(bridge.WalledOff());

            static (int, int) EndsOf(Stretch stretch) =>
                (Mathf.RoundToInt(stretch.from / MetresBetweenPoints), Mathf.RoundToInt(stretch.to / MetresBetweenPoints));
        }

        /// <summary>Whether a Vehicle at this place is beneath a Roof or hidden by its edge.</summary>
        /// <param name="number">Counts from 0 through the Roofs.</param>
        public bool IsBeneathRoof(int number, Vector3 place)
        {
            var roof = roofs[number];
            var from = Mathf.FloorToInt(roof.stretch.from / MetresBetweenPoints);
            var point = NearestPoint(place, from, Mathf.CeilToInt(roof.stretch.to / MetresBetweenPoints) - from + 1);
            var offset = place - CentreLine[point];
            var height = Vector3.Dot(offset, UpAt(point));
            return roof.Reaches(point * MetresBetweenPoints + Vector3.Dot(offset, ForwardAt(point)))
                && Mathf.Abs(Vector3.Dot(offset, RightAt(point))) < roadWidth / 2f && height > -HeightTolerance && height < roof.height;
        }

        /// <summary>Across the road to the right at a point of the centre line, leaning where the road does.</summary>
        public Vector3 RightAt(int point) => (rights ??= DeriveRights())[point];

        /// <summary>m that a Bridge raises the road at a point of the centre line, 0 where there is none.</summary>
        public float RiseAt(int point) => CentreLine.Count > 0 ? rises[point] : 0f;

        /// <summary>Whether another part of the road can pass beneath this point of the centre line.</summary>
        public bool IsOpenBelow(int point) => CentreLine.Count > 0 && isOpenBelow[point];

        /// <summary>Straight away from the surface of the road.</summary>
        public Vector3 UpAt(int point) => Vector3.Cross(ForwardAt(point), RightAt(point)).normalized;

        /// <summary>A place beside a point of the centre line, metres to the right or negative to the left.</summary>
        public Vector3 PointBeside(int point, float metres) => CentreLine[point] + RightAt(point) * metres;

        /// <summary>How far a place is beside a point of the centre line, in m to the right or negative to the left.</summary>
        public float LaneOf(Vector3 place, int point) => Vector3.Dot(place - CentreLine[point], RightAt(point));

        /// <summary>Standing on the road and facing along it. Counts on after a whole lap.</summary>
        /// <param name="metres">Along the road from the start line.</param>
        /// <param name="beside">m to the right of the middle or negative to the left.</param>
        public Pose PoseAt(double metres, float beside)
        {
            var count = CentreLine.Count;
            var point = (int)(metres % count);
            var next = (point + 1) % count;
            var share = (float)(metres % count - point);
            return new Pose(
                Vector3.Lerp(PointBeside(point, beside), PointBeside(next, beside), share),
                Quaternion.Slerp(DirectionAt(point), DirectionAt(next), share));
        }

        Quaternion DirectionAt(int point) => Quaternion.LookRotation(ForwardAt(point), UpAt(point));

        /// <summary>m along the middle of the road, all the way round.</summary>
        public float Length => CentreLine.Count * MetresBetweenPoints;

        /// <summary>The left edge of the road at a point of the centre line, or that of the Pit Lane where there is one. In m from the middle of the road, so negative.</summary>
        public float LeftEdgeAt(int point) => HasPitLaneAt(point, out var left, out _) ? left : -roadWidth / 2f;

        /// <summary>The edges of the Pit Lane beside a point of the centre line, in m from the middle of the road.</summary>
        /// <returns>False where there is none.</returns>
        public bool HasPitLaneAt(int point, out float left, out float right) =>
            pitLane.IsThere(point * MetresBetweenPoints, Length, roadWidth / 2f, out left, out right);

        /// <summary>The point of the centre line where the Pit Lane begins, and how many points further on it ends. No points without one.</summary>
        public (int point, int count) PitLaneStretch =>
            (Mathf.RoundToInt(Mathf.Repeat(pitLane.from, Length) / MetresBetweenPoints), Mathf.RoundToInt(pitLane.length / MetresBetweenPoints));

        /// <summary>Where Vehicles drive between the Refuelling Bays, in m from the middle of the road.</summary>
        public float WayThroughPitLane => pitLane.WayBetweenRows(roadWidth / 2f);

        /// <summary>The middle of each Refuelling Bay, looking along the road. None without a Pit Lane.</summary>
        public IReadOnlyList<Pose> RefuellingBays => refuellingBays ??= pitLane.Bays(roadWidth / 2f).Select(bay => PoseAt(Mathf.Repeat(bay.metres, Length), bay.beside)).ToArray();

        /// <summary>In m, across and along the road.</summary>
        public Vector2 RefuellingBaySize => pitLane.BaySize;

        /// <summary>Whether a place is in one of the Refuelling Bays, on the ground or a little above it.</summary>
        public bool IsInRefuellingBay(Vector3 place)
        {
            for (var bay = 0; bay < RefuellingBays.Count; bay++)
                if (IsInRefuellingBay(bay, place)) return true;
            return false;
        }

        /// <param name="number">Counts from 0 through the Refuelling Bays.</param>
        public bool IsInRefuellingBay(int number, Vector3 place)
        {
            var bay = RefuellingBays[number];
            var offset = Quaternion.Inverse(bay.rotation) * (place - bay.position);
            return Mathf.Abs(offset.x) <= RefuellingBaySize.x / 2f && Mathf.Abs(offset.z) <= RefuellingBaySize.y / 2f && Mathf.Abs(offset.y) < HeightTolerance;
        }

        /// <summary>Whether a place is in the Pit Lane, on the ground or a little above it.</summary>
        public bool IsInPitLane(Vector3 place)
        {
            // Only along the lane, because another part of the road may be nearer than the one that it belongs to.
            var point = NearestPoint(place, Mathf.FloorToInt(pitLane.from / MetresBetweenPoints), Mathf.CeilToInt(pitLane.length / MetresBetweenPoints) + 1);
            if (!HasPitLaneAt(point, out var left, out var right)) return false;
            var offset = place - CentreLine[point];
            var beside = Vector3.Dot(offset, RightAt(point));
            return beside > left && beside < right && Mathf.Abs(Vector3.Dot(offset, UpAt(point))) < HeightTolerance;
        }

        /// <summary>The point of the centre line that is nearest to a place.</summary>
        /// <param name="last">
        /// Where it was a moment ago. Keeps to this part of the road as long as the place is near it, so that
        /// another part passing close by or above is not mistaken for it.
        /// </param>
        public int NearestPoint(Vector3 place, int? last = null)
        {
            if (last is { } start)
            {
                var near = NearestPoint(place, start - PointsToSearch, 2 * PointsToSearch);
                if (IsNear(near, place)) return near;
            }
            return NearestPoint(place, 0, CentreLine.Count);
        }

        /// <summary>How far a place is along the road from a Checkpoint, at the most up to the next one.</summary>
        public float MetresPast(int checkpoint, Vector3 place)
        {
            var from = PointOf(checkpoint);
            var length = PointOf(checkpoint + 1) - from;
            var nearest = NearestPoint(place, from, length + 1);
            var points = (nearest - from + CentreLine.Count) % CentreLine.Count;
            return Mathf.Clamp(points + Vector3.Dot(place - CentreLine[nearest], ForwardAt(nearest)), 0f, length);
        }

        /// <summary>Whether a place is on or close to the road between a Checkpoint and the next one.</summary>
        public bool IsRightAfter(int checkpoint, Vector3 place)
        {
            var from = PointOf(checkpoint);
            var length = PointOf(checkpoint + 1) - from;
            var nearest = NearestPoint(place, from, length + 1);
            return nearest != (from + length) % CentreLine.Count && IsNear(nearest, place);
        }

        /// <summary>Whether a place is on or close to the road at a point of the centre line.</summary>
        bool IsNear(int point, Vector3 place) => Vector3.Distance(CentreLine[point], place) < roadWidth && IsOnLevelOf(point, place);

        /// <summary>Whether a place is not on another road that passes above or beneath a point of the centre line. Without Bridges there is none.</summary>
        public bool IsOnLevelOf(int point, Vector3 place)
        {
            if (bridges.Length == 0) return true;
            var height = Vector3.Dot(place - CentreLine[point], UpAt(point));
            return height < Bridge.LeastAbove && (RiseAt(point) <= 0f || height > -Bridge.LeastBelow);
        }

        /// <summary>The point of the centre line at which a Checkpoint lies. Counts on after the last one.</summary>
        public int PointOf(int checkpoint) => checkpoint * CentreLine.Count / checkpointCount;

        int NearestPoint(Vector3 place, int from, int count)
        {
            var nearest = 0;
            var smallest = float.MaxValue;
            for (var i = from; i < from + count; i++)
            {
                var point = (i + CentreLine.Count) % CentreLine.Count;
                var distance = (CentreLine[point] - place).sqrMagnitude;
                if (distance >= smallest) continue;
                // A road above or below is further away than the edge of the one that it belongs to.
                if (!IsOnLevelOf(point, place)) distance += roadWidth * roadWidth;
                if (distance >= smallest) continue;
                smallest = distance;
                nearest = point;
            }
            return nearest;
        }

        /// <summary>The ground all around and below the road.</summary>
        public Land Land => land ??= Land.Around(this);

        /// <summary>How high the land would be without the road. Only the ground beneath water is below the Track itself.</summary>
        public float LandHeightAt(Vector3 place) =>
            transform.position.y + river.ShapeLand(place.x, place.z, LandHeightWithoutWater(place) - transform.position.y) - sea.depth * sea.ShareAt(place.x, place.z);

        /// <summary>The same without a River and as if the Sea were level with the Track.</summary>
        float LandHeightWithoutWater(Vector3 place, bool withoutMoundsAboveRoad = false)
        {
            // Level along the start and finish straight, so that nobody rolls away before the start.
            var (start, across) = startLine ??= DeriveStartLine();
            var beside = Mathf.Abs(Vector3.Dot(place - start, across));
            var rolling = Mathf.SmoothStep(0f, 1f, (beside - FlatBesideStart) / MetresToStartRolling);

            var height = rollingHeight * rolling * FractalNoise(place.x / MetresBetweenRolls, place.z / MetresBetweenRolls);
            foreach (var mound in mounds)
                if (!withoutMoundsAboveRoad || !mound.isAboveRoad) height += mound.HeightAt(place.x, place.z);
            return transform.position.y + Mathf.Max(0f, height) * (1f - sea.ShareAt(place.x, place.z));
        }

        /// <summary>Large rolls with ever smaller ones on top, as in nature. About 0 to 1.</summary>
        static float FractalNoise(float x, float z)
        {
            // Away from 0, where the noise mirrors itself.
            var height = Mathf.PerlinNoise(100f + x, 100f + z);
            var weight = 1f;
            for (var i = 1; i < SizesOfRolls; i++)
            {
                (x, z) = (x * 2.3f + 7.7f, z * 2.3f + 3.1f);
                weight *= SmallerRollsWeight;
                height += weight * (Mathf.PerlinNoise(100f + x, 100f + z) - 0.5f);
            }
            return height;
        }

        /// <summary>Whether a place on the ground belongs neither to the road nor to the Pit Lane.</summary>
        public bool IsBesideRoad(Vector3 place)
        {
            var point = NearestPoint(place);
            var offset = place - CentreLine[point];
            var height = Vector3.Dot(offset, UpAt(point));
            var across = Vector3.ProjectOnPlane(offset, UpAt(point)).magnitude;
            return (Mathf.Abs(height) > HeightTolerance || across > roadWidth / 2f) && !IsInPitLane(place);
        }

        /// <summary>Whether a place on the ground is in a Puddle, in the River or in the Sea.</summary>
        public bool IsWet(Vector3 place) => place.y < WaterLevelAt(place) || IsInPuddle(place);

        /// <summary>Whether a place on the ground is in a puddle.</summary>
        public bool IsInPuddle(Vector3 place)
        {
            foreach (var puddle in puddles)
            {
                var middle = PoseAt(puddle.metres, puddle.beside);
                var offset = Quaternion.Inverse(middle.rotation) * (place - middle.position);
                if (Mathf.Abs(offset.y) < HeightTolerance && puddle.Has(new Vector2(offset.x, offset.z))) return true;
            }
            return false;
        }

        /// <summary>A place on the road at the edge of a puddle or between that and its middle.</summary>
        /// <param name="angle">In radians, 0 is to the right.</param>
        /// <param name="share">0 in the middle, 1 at the edge.</param>
        public Vector3 PointIn(Puddle puddle, float angle, float share)
        {
            var middle = PoseAt(puddle.metres, puddle.beside);
            var edge = puddle.EdgeAt(angle);
            var place = middle.position + middle.rotation * new Vector3(edge.x, 0f, edge.y) * share;
            // The road can bend up or down on the way there.
            var point = NearestPoint(place);
            return place - Vector3.Project(place - CentreLine[point], UpAt(point));
        }

        /// <summary>Whether the middle of a Vehicle is so far below the ground or in water that nothing leads back up.</summary>
        public bool IsTooDeep(Vector3 place) => transform.position.y - place.y > DeepestWayBack || place.y < WaterLevelAt(place) - DeepestToWade;

        public override bool IsLost(Vector3 place) => IsTooDeep(place);

        internal override StepFacts FactsOfMoving(Vector3 from, Vector3 to, out float share)
        {
            var facts = new StepFacts { IsInRefuellingBay = IsInRefuellingBay(to) };
            for (var i = 0; i < Checkpoints.Count; i++)
                if (Checkpoints[i].IsPassed(from, to, out var backwards, out share))
                {
                    (facts.PassedCheckpoint, facts.Backwards) = (i, backwards);
                    return facts;
                }
            share = 1f;
            return facts;
        }

        /// <summary>Anywhere on the road but where fast Vehicles would fly over it on a Jump.</summary>
        public override Pose? RandomPlace(float roomToEdge)
        {
            var room = roadWidth / 2f - roomToEdge;
            var pose = PoseAt(Random.Range(0f, Length), Random.Range(-room, room));
            return IsFlownOver(NearestPoint(pose.position)) ? (Pose?)null : pose;
        }

        public override bool CanLandAt(Vector3 place, Vector3 forward)
        {
            var point = NearestPoint(place);
            return Mathf.Abs(LaneOf(place, point)) <= roadWidth / 2f - RoomToLand && Vector3.Angle(ForwardAt(point), forward) <= WidestTurnWhileFlying;
        }

        public override bool IsPuddleBelow(Vector3 place)
        {
            var point = NearestPoint(place);
            return IsInPuddle(place - Vector3.Project(place - CentreLine[point], UpAt(point)));
        }

        /// <summary>Has to be called after the curve was changed.</summary>
        public void Refresh()
        {
            centreLine = racingLine = rights = null;
            rises = null;
            isOpenBelow = null;
            land = null;
            startLine = null;
            river.Refresh();
            checkpoints = null;
            refuellingBays = null;
        }

        /// <summary>The direction of the Race at a point of the centre line.</summary>
        public Vector3 ForwardAt(int point)
        {
            var count = CentreLine.Count;
            return (CentreLine[(point + 1) % count] - CentreLine[(point + count - 1) % count]).normalized;
        }

        (Vector3 middle, Vector3 across) DeriveStartLine()
        {
            var curve = GetComponent<SplineContainer>();
            return (curve.EvaluatePosition(0f), Vector3.Cross(Vector3.up, curve.EvaluateTangent(0f)).normalized);
        }

        Vector3[] DeriveCentreLine()
        {
            var curve = GetComponent<SplineContainer>();
            var length = curve.Spline.GetLength();
            var points = new Vector3[Mathf.RoundToInt(length / MetresBetweenPoints)];
            for (var i = 0; i < points.Length; i++)
            {
                var share = curve.Spline.ConvertIndexUnit(length * i / points.Length, PathIndexUnit.Distance, PathIndexUnit.Normalized);
                points[i] = curve.EvaluatePosition(share);
            }

            // The road follows the land, but smoother, and then gets its own shape.
            var heights = new float[points.Length];
            for (var i = 0; i < points.Length; i++) heights[i] = LandHeightWithoutWater(points[i], withoutMoundsAboveRoad: true) - transform.position.y;
            var reach = Mathf.RoundToInt(MetresToSmoothTheRoadOver / MetresBetweenPoints);
            for (var i = 0; i < points.Length; i++)
            {
                var sum = 0f;
                for (var near = -reach; near <= reach; near++) sum += heights[(i + near + points.Length) % points.Length];
                points[i].y += sum / (2 * reach + 1) + HeightAt(length * i / points.Length);
            }
            LeadThroughRiver(points);

            rises = new float[points.Length];
            isOpenBelow = new bool[points.Length];
            foreach (var bridge in bridges)
                for (var i = 0; i < points.Length; i++)
                {
                    var metres = length * i / points.Length;
                    rises[i] += bridge.RiseAt(metres);
                    isOpenBelow[i] |= bridge.IsOpenBelow(metres);
                    points[i].y += bridge.RiseAt(metres);
                }
            return points;
        }

        /// <summary>Leads the road down into the River and out of it again wherever there are no planks across it.</summary>
        void LeadThroughRiver(Vector3[] points)
        {
            if (!river.IsThere) return;
            var isInFord = new bool[points.Length];
            for (var i = 0; i < points.Length; i++) isInFord[i] = river.Covers(points[i].x, points[i].z) && !IsPlanked(i);

            var reach = Mathf.RoundToInt(MetresToFord / MetresBetweenPoints);
            for (var i = 0; i < points.Length; i++)
                for (var away = 0; away <= reach; away++)
                {
                    var ahead = (i + away) % points.Length;
                    var behind = (i - away + points.Length) % points.Length;
                    if (!isInFord[ahead] && !isInFord[behind]) continue;
                    var ford = points[isInFord[ahead] ? ahead : behind];
                    var bank = transform.position.y + river.NearestTo(ford.x, ford.z).level + River.HeightOfBanks;
                    var ground = bank - River.HeightOfBanks - DepthOfFords;
                    // Lower land must not be flooded.
                    var metres = away * MetresBetweenPoints;
                    var dry = Mathf.Max(points[i].y, Mathf.Lerp(bank, points[i].y, Mathf.SmoothStep(0f, 1f, (metres - MetresToBank) / (MetresToFord - MetresToBank))));
                    var least = Mathf.Lerp(ground, Mathf.Min(bank, dry), Mathf.SmoothStep(0f, 1f, metres / MetresToBank));
                    points[i].y = Mathf.Max(least, Mathf.Lerp(ground, dry, Mathf.SmoothStep(0f, 1f, metres / MetresToFord)));
                    break;
                }
        }

        /// <summary>Above the land. A leaning road is raised so far that its lower edge stays where it was.</summary>
        float HeightAt(float metres)
        {
            var height = roadWidth / 2f * Mathf.Sin(Mathf.Abs(BankingAt(metres)) * Mathf.Deg2Rad);
            foreach (var wave in waves) height += wave.HeightAt(metres);
            foreach (var jump in jumps) height += jump.HeightAt(metres);
            return height;
        }

        float BankingAt(float metres)
        {
            var degrees = 0f;
            foreach (var banking in bankings)
                if (banking.stretch.Has(metres)) degrees += banking.DegreesAt(metres);
            return degrees;
        }

        Vector3[] DeriveRights()
        {
            var length = GetComponent<SplineContainer>().Spline.GetLength();
            var across = new Vector3[CentreLine.Count];
            for (var i = 0; i < across.Length; i++)
            {
                var level = Vector3.Cross(Vector3.up, ForwardAt(i)).normalized;
                var lean = BankingAt(length * i / across.Length) * Mathf.Deg2Rad;
                across[i] = level * Mathf.Cos(lean) + Vector3.up * Mathf.Sin(lean);
            }
            return across;
        }

        Vector3[] DeriveRacingLine()
        {
            var centre = CentreLine;
            var line = new Vector3[centre.Count];
            for (var i = 0; i < line.Length; i++) line[i] = centre[i];

            // Pulls the line tight like a rubber band that cannot leave the road.
            for (var round = 0; round < RacingLineSmoothing; round++)
                for (var i = 0; i < line.Length; i++)
                {
                    var middle = (line[(i + line.Length - 1) % line.Length] + line[(i + 1) % line.Length]) / 2f;
                    var right = RightAt(i);
                    var room = roadWidth / 2f - RacingLineRoomToEdge;
                    line[i] = centre[i] + right * Mathf.Clamp(Vector3.Dot(middle - centre[i], right), -room, room);
                }
            return line;
        }

        Checkpoint[] DeriveCheckpoints()
        {
            var spread = new Checkpoint[checkpointCount];
            for (var i = 0; i < spread.Length; i++)
            {
                var point = PointOf(i);
                // Whoever drives across the mountain above a tunnel does not pass it.
                var height = RoomBeneathRoof(point) ?? (bridges.Length > 0 ? Bridge.LeastAbove : HeightOfCheckpoints);
                spread[i] = new Checkpoint(CentreLine[point], ForwardAt(point), RightAt(point), LeftEdgeAt(point), roadWidth / 2f, RiseAt(point) > 0f ? Bridge.LeastBelow : DepthOfCheckpoints, height);
            }
            return spread;
        }
    }
}
