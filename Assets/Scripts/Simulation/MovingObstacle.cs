using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// An Obstacle that moves around the Track, across the road or along a Route and lets nobody stop it. Where it is depends on nothing but
    /// the time, so that it is at the same place on all PCs.
    /// </summary>
    public sealed class MovingObstacle : Obstacle
    {
        // More than rounding, less than it drives in a step.
        const float Tolerance = 0.01f;

        // m that anything is long that needs no more room than a Vehicle.
        const float UsualLength = 5f;

        [SerializeField, Tooltip("The one in the scene if empty")] Track track;
        [SerializeField, Min(0f), Tooltip("m/s")] float speed = 5f;
        [SerializeField, Min(0f), Tooltip("m along the road from the start line, or of the Route")] float startsAt = 266f;
        [SerializeField, Tooltip("m from the middle of the road, positive to the right")] float beside = -3.1f;
        [SerializeField, Min(0f), Tooltip("m that it swings to either side of that")] float swing;
        [SerializeField, Min(0.1f), Tooltip("From one side to the other and back")] float secondsOfSwing = 8f;

        [SerializeField, Min(0), Tooltip("Of the Track, counting from 1. Along the road if 0")] int route;

        Rigidbody body;
        double secondsOnTheWay;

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

        /// <summary>Null if it moves along the road.</summary>
        public Route Route => route > 0 ? track.Routes[route - 1] : null;

        /// <summary>m from the front to the back.</summary>
        public float Length { get; private set; }

        /// <summary>m that something reaches further from its middle than a Vehicle does, such as a tram.</summary>
        internal static float ReachBeyondVehicle(Rigidbody body) =>
            body.TryGetComponent<MovingObstacle>(out var moving) ? Mathf.Max(0f, moving.Length - UsualLength) / 2f : 0f;

        protected override void Awake()
        {
            body = GetComponent<Rigidbody>();
            Length = GetComponent<BoxCollider>().size.z;
            if (!track) track = FindAnyObjectByType<Track>();
            var start = PoseAt(0d);
            transform.SetPositionAndRotation(start.position, start.rotation);
            base.Awake();
        }

        /// <summary>Drives it there in the next physics step, no matter where it was before.</summary>
        /// <param name="seconds">Since it set off.</param>
        public void DriveTo(double seconds)
        {
            StartFromBefore(seconds);
            var now = PoseAt(seconds);
            body.Move(now.position, now.rotation);
        }

        /// <summary>Puts the body where it has to be one step before that time.</summary>
        public void StartFromBefore(double seconds)
        {
            secondsOnTheWay = seconds;
            // Otherwise it would push others away much too fast after a jump in time.
            var last = System.Math.Max(0d, seconds - Time.fixedDeltaTime);
            // Nor may it sweep back to the beginning.
            var before = PoseAt(Route?.JumpsBetween(MetresAt(last), MetresAt(seconds)) == true ? seconds : last);
            if (Vector3.Distance(body.position, before.position) <= Tolerance) return;
            body.position = before.position;
            body.rotation = before.rotation;
        }

        /// <summary>m from the middle of the road where it will be then, positive to the right.</summary>
        /// <param name="seconds">From now on.</param>
        /// <param name="point">Of the centre line, where it is now.</param>
        public float LaneIn(float seconds, int point) =>
            route > 0 ? track.LaneOf(PoseAt(secondsOnTheWay + seconds).position, point) : LaneAt(secondsOnTheWay + seconds);

        /// <param name="seconds">Since it set off.</param>
        public Pose PoseAt(double seconds) => Route is { } way ? track.PoseAlong(way, MetresAt(seconds)) : track.PoseAt(MetresAt(seconds), LaneAt(seconds));

        double MetresAt(double seconds) => startsAt + speed * seconds;

        float LaneAt(double seconds)
        {
            // Those that are spread around the Track are not in step.
            var swings = seconds / secondsOfSwing + startsAt / track.Length;
            return beside + swing * Mathf.Sin((float)(swings % 1d) * 2f * Mathf.PI);
        }
    }
}
