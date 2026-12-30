using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// An Obstacle that moves by itself and lets nobody stop it. Where it is depends on nothing but the time, so that it is
    /// at the same place on all PCs.
    /// </summary>
    public abstract class TimedObstacle : Obstacle
    {
        // More than rounding, less than it moves in a step.
        const float Tolerance = 0.01f;

        // m that anything is long that needs no more room than a Vehicle.
        const float UsualLength = 5f;

        Rigidbody body;

        /// <summary>Since it set off.</summary>
        private protected double SecondsOnTheWay { get; private set; }

        /// <summary>m from the front to the back.</summary>
        public float Length { get; private set; }

        /// <summary>m from one side to the other.</summary>
        public float Width { get; private set; }

        /// <summary>m that something reaches further from its middle than a Vehicle does, such as a tram.</summary>
        internal static float ReachBeyondVehicle(Rigidbody body) =>
            body.TryGetComponent<TimedObstacle>(out var timed) ? Mathf.Max(0f, timed.Length - UsualLength) / 2f : 0f;

        protected override void Awake()
        {
            body = GetComponent<Rigidbody>();
            var size = GetComponent<BoxCollider>().size;
            (Width, Length) = (size.x, size.z);
            var start = PoseAt(0d);
            transform.SetPositionAndRotation(start.position, start.rotation);
            base.Awake();
        }

        /// <param name="seconds">Since it set off.</param>
        public abstract Pose PoseAt(double seconds);

        /// <summary>Where it will be.</summary>
        /// <param name="seconds">From now on.</param>
        public Pose PoseIn(float seconds) => PoseAt(SecondsOnTheWay + seconds);

        /// <summary>Whether anybody can run into it then.</summary>
        /// <param name="seconds">From now on.</param>
        public bool CanBeHitIn(float seconds) => CanBeHitAt(SecondsOnTheWay + seconds);

        /// <param name="seconds">Since it set off.</param>
        protected virtual bool CanBeHitAt(double seconds) => true;

        /// <summary>Whether it goes back to the beginning between two times without driving there.</summary>
        protected virtual bool JumpsBetween(double from, double to) => false;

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
            SecondsOnTheWay = seconds;
            // Otherwise it would push others away much too fast after a jump in time.
            var last = System.Math.Max(0d, seconds - Time.fixedDeltaTime);
            // Nor may it sweep back to the beginning.
            var before = PoseAt(JumpsBetween(last, seconds) ? seconds : last);
            if (Vector3.Distance(body.position, before.position) <= Tolerance) return;
            body.position = before.position;
            body.rotation = before.rotation;
        }
    }
}
