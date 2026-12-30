using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>An Obstacle that moves around the Track, across the road or along a Route.</summary>
    public sealed class MovingObstacle : TimedObstacle
    {
        [SerializeField, Tooltip("The one in the scene if empty")] Track track;
        [SerializeField, Min(0f), Tooltip("m/s")] float speed = 5f;
        [SerializeField, Min(0f), Tooltip("m along the road from the start line, or of the Route")] float startsAt = 266f;
        [SerializeField, Tooltip("m from the middle of the road, positive to the right")] float beside = -3.1f;
        [SerializeField, Min(0f), Tooltip("m that it swings to either side of that")] float swing;
        [SerializeField, Min(0.1f), Tooltip("From one side to the other and back")] float secondsOfSwing = 8f;

        [SerializeField, Min(0), Tooltip("Of the Track, counting from 1. Along the road if 0")] int route;

        /// <summary>m from the middle of the road, positive to the right. In the middle of its swing.</summary>
        public float Beside => beside;

        /// <summary>m that it swings to either side of that.</summary>
        public float Swing => swing;

        /// <summary>m/s along the road or its Route.</summary>
        public float Speed => speed;

        /// <summary>m along the road from the start line, or of the Route. Several of a kind differ in it.</summary>
        public float StartsAt { get => startsAt; set => startsAt = value; }

        /// <summary>Which Route of the Track it takes, counting from 1, or 0 for along the road. Several of a kind can have different ones.</summary>
        public int RouteNumber { get => route; set => route = value; }

        Route Route => route > 0 ? track.Routes[route - 1] : null;

        protected override void Awake()
        {
            if (!track) track = FindAnyObjectByType<Track>();
            base.Awake();
        }

        protected override bool JumpsBetween(double from, double to) => Route?.JumpsBetween(MetresAt(from), MetresAt(to)) == true;

        /// <summary>m from the middle of the road where it will be then, positive to the right.</summary>
        /// <param name="seconds">From now on.</param>
        /// <param name="point">Of the centre line, where it is now.</param>
        public float LaneIn(float seconds, int point) =>
            route > 0 ? track.LaneOf(PoseIn(seconds).position, point) : LaneAt(SecondsOnTheWay + seconds);

        /// <param name="seconds">Since it set off.</param>
        public override Pose PoseAt(double seconds) => Route is { } way ? track.PoseAlong(way, MetresAt(seconds)) : track.PoseAt(MetresAt(seconds), LaneAt(seconds));

        double MetresAt(double seconds) => startsAt + speed * seconds;

        float LaneAt(double seconds)
        {
            // Those that are spread around the Track are not in step.
            var swings = seconds / secondsOfSwing + startsAt / track.Length;
            return beside + swing * Mathf.Sin((float)(swings % 1d) * 2f * Mathf.PI);
        }
    }
}
