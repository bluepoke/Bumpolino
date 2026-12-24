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

        [SerializeField, Min(4f), Tooltip("m")] float roadWidth = 10f;
        [SerializeField, Min(3)] int checkpointCount = 20;

        Vector3[] centreLine;
        Vector3[] racingLine;
        Checkpoint[] checkpoints;

        public float RoadWidth => roadWidth;

        /// <summary>The middle of the road, about every metre, from the start line all the way round.</summary>
        public IReadOnlyList<Vector3> CentreLine => centreLine ??= DeriveCentreLine();

        /// <summary>Cuts the corners as far as the road allows. Has as many points as the centre line.</summary>
        public IReadOnlyList<Vector3> RacingLine => racingLine ??= DeriveRacingLine();

        /// <summary>Evenly spread along the road. The first one is the start and finish line.</summary>
        public IReadOnlyList<Checkpoint> Checkpoints => checkpoints ??= DeriveCheckpoints();

        /// <summary>The level direction to the right of the road at a point of the centre line.</summary>
        public Vector3 RightAt(int point) => Vector3.Cross(Vector3.up, ForwardAt(point)).normalized;

        /// <summary>A place beside a point of the centre line, metres to the right or negative to the left.</summary>
        public Vector3 PointBeside(int point, float metres) => CentreLine[point] + RightAt(point) * metres;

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
            var offset = place - CentreLine[NearestPoint(place)];
            return Mathf.Abs(offset.y) > HeightTolerance || Vector3.ProjectOnPlane(offset, Vector3.up).magnitude > roadWidth / 2f;
        }

        /// <summary>Whether a place lies so far below the road that nothing leads back up.</summary>
        public bool IsFarBelowRoad(Vector3 place) => CentreLine[NearestPoint(place)].y - place.y > DeepestWayBack;

        /// <summary>Has to be called after the curve was changed.</summary>
        public void Refresh()
        {
            centreLine = racingLine = null;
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
            }
            return points;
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
                spread[i] = new Checkpoint(CentreLine[point], ForwardAt(point), roadWidth);
            }
            return spread;
        }
    }
}
