using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A closed circuit along a freely drawn curve. The curve starts at the start and finish line and runs in
    /// the direction of the Race. Everything else is derived from it.
    /// </summary>
    [RequireComponent(typeof(SplineContainer))]
    public sealed class Track : MonoBehaviour
    {
        const float MetresBetweenPoints = 1f;
        const int PointsToSearch = 15;
        const float RacingLineRoomToEdge = 2f;
        const int RacingLineSmoothing = 300;
        const float HeightTolerance = 1f;
        const float DeepestWayBack = 3f;

        // m outwards for every m down, gentle enough to drive back up.
        const float VergeSlope = 1.5f;
        const int MetresToMeasureBend = 4;

        [SerializeField, Min(4f), Tooltip("m")] float roadWidth = 10f;
        [SerializeField, Min(3)] int checkpointCount = 20;
        [SerializeField] Hill[] hills = { };
        [SerializeField] Waves[] waves = { };
        [SerializeField] Banking[] bankings = { };

        Vector3[] centreLine;
        Vector3[] rights;
        Vector3[] racingLine;
        Checkpoint[] checkpoints;

        public float RoadWidth => roadWidth;

        /// <summary>The middle of the road, about every metre, from the start line all the way round.</summary>
        public IReadOnlyList<Vector3> CentreLine => centreLine ??= DeriveCentreLine();

        /// <summary>Cuts the corners as far as the road allows. Has as many points as the centre line.</summary>
        public IReadOnlyList<Vector3> RacingLine => racingLine ??= DeriveRacingLine();

        /// <summary>Evenly spread along the road. The first one is the start and finish line.</summary>
        public IReadOnlyList<Checkpoint> Checkpoints => checkpoints ??= DeriveCheckpoints();

        /// <summary>Across the road to the right at a point of the centre line, leaning where the road does.</summary>
        public Vector3 RightAt(int point) => (rights ??= DeriveRights())[point];

        /// <summary>Straight away from the surface of the road.</summary>
        public Vector3 UpAt(int point) => Vector3.Cross(ForwardAt(point), RightAt(point)).normalized;

        /// <summary>A place beside a point of the centre line, metres to the right or negative to the left.</summary>
        public Vector3 PointBeside(int point, float metres) => CentreLine[point] + RightAt(point) * metres;

        /// <summary>
        /// Where the slope beside the raised road ends. That is on the ground, except on the inside of a tight bend:
        /// there it ends at the centre of the bend, because slopes reaching further would run through each other.
        /// </summary>
        /// <param name="side">-1 for the left side of the road, 1 for the right one.</param>
        public Vector3 VergeFoot(int point, int side)
        {
            var edge = PointBeside(point, side * roadWidth / 2f);
            var outwards = Vector3.ProjectOnPlane(RightAt(point), Vector3.up).normalized * side;
            var reach = Mathf.Max(0f, edge.y - transform.position.y) * VergeSlope;
            reach = Mathf.Min(reach, Mathf.Max(0f, BendRadiusTowards(point, side) - roadWidth / 2f));
            return edge + outwards * reach + Vector3.down * (reach / VergeSlope);
        }

        /// <summary>Of the bend around that side of the road. Endless where the road is straight or bends away.</summary>
        float BendRadiusTowards(int point, int side)
        {
            var count = CentreLine.Count;
            var before = ForwardAt((point + count - MetresToMeasureBend) % count);
            var after = ForwardAt((point + MetresToMeasureBend) % count);
            var turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(before, Vector3.up), Vector3.ProjectOnPlane(after, Vector3.up), Vector3.up) * side;
            return turn > 0f ? 2 * MetresToMeasureBend * MetresBetweenPoints / (turn * Mathf.Deg2Rad) : float.PositiveInfinity;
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
                if (Vector3.Distance(CentreLine[near], place) < roadWidth) return near;
            }
            return NearestPoint(place, 0, CentreLine.Count);
        }

        int NearestPoint(Vector3 place, int from, int count)
        {
            var nearest = 0;
            var smallest = float.MaxValue;
            for (var i = from; i < from + count; i++)
            {
                var point = (i + CentreLine.Count) % CentreLine.Count;
                var distance = (CentreLine[point] - place).sqrMagnitude;
                if (distance >= smallest) continue;
                smallest = distance;
                nearest = point;
            }
            return nearest;
        }

        /// <summary>Whether a place on the ground does not belong to the road.</summary>
        public bool IsBesideRoad(Vector3 place)
        {
            var point = NearestPoint(place);
            var offset = place - CentreLine[point];
            var height = Vector3.Dot(offset, UpAt(point));
            var across = Vector3.ProjectOnPlane(offset, UpAt(point)).magnitude;
            return Mathf.Abs(height) > HeightTolerance || across > roadWidth / 2f;
        }

        /// <summary>Whether a place lies so far below the ground that nothing leads back up.</summary>
        public bool IsFarBelowGround(Vector3 place) => transform.position.y - place.y > DeepestWayBack;

        /// <summary>Has to be called after the curve was changed.</summary>
        public void Refresh()
        {
            centreLine = racingLine = rights = null;
            checkpoints = null;
        }

        /// <summary>The direction of the Race at a point of the centre line.</summary>
        public Vector3 ForwardAt(int point)
        {
            var count = CentreLine.Count;
            return (CentreLine[(point + 1) % count] - CentreLine[(point + count - 1) % count]).normalized;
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
                points[i].y += HeightAt(length * i / points.Length);
            }
            return points;
        }

        /// <summary>Above the curve. A leaning road is raised so far that its lower edge stays where it was.</summary>
        float HeightAt(float metres)
        {
            var height = roadWidth / 2f * Mathf.Sin(Mathf.Abs(BankingAt(metres)) * Mathf.Deg2Rad);
            foreach (var hill in hills) height += hill.HeightAt(metres);
            foreach (var wave in waves) height += wave.HeightAt(metres);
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
                var point = i * CentreLine.Count / spread.Length;
                spread[i] = new Checkpoint(CentreLine[point], ForwardAt(point), RightAt(point), roadWidth);
            }
            return spread;
        }
    }
}
