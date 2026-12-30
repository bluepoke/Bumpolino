using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A cannonball that the Fort fires at the road again and again. What hits Vehicles is only its blow, which bursts out of
    /// the road where the ball lands and is gone again at once: a ball that came down on a Vehicle would squeeze it against
    /// the road.
    /// </summary>
    public sealed class Cannonball : TimedObstacle
    {
        // m/s when it leaves the road, enough for a Crash.
        const float SpeedUp = 18f;

        // m/s along the way the ball came, so that it pushes others away.
        const float SpeedAlong = 11f;

        // Leans that way too, for the same reason.
        const float Degrees = 25f;

        // m above the road
        const float Highest = 0.7f;

        // m that it waits below the road.
        const float Depth = 1.2f;

        // m
        const float FarthestInStep = 0.5f;

        const float Deceleration = SpeedUp * SpeedUp / (2f * Highest);
        const float SecondsAboveRoad = 2f * SpeedUp / Deceleration;

        [SerializeField, Min(0), Tooltip("Which of the shots of the Fort it is")] int shot;

        Fort fort;
        float height;

        /// <summary>Which of the shots of the Fort it is.</summary>
        public int Shot { get => shot; set => shot = value; }

        Fort Fort => fort ? fort : fort = FindAnyObjectByType<Fort>();

        protected override void Awake()
        {
            height = GetComponent<BoxCollider>().size.y;
            base.Awake();
        }

        public override Pose PoseAt(double seconds)
        {
            var target = Fort.TargetOf(shot).position;
            var way = Vector3.ProjectOnPlane(target - Fort.MuzzleOf(shot), Vector3.up).normalized;
            var passed = SecondsSinceLanding(seconds);
            // It sets off a moment before, so that it is already fast when it gets to the road.
            var top = Mathf.Max(-Depth, SpeedUp * passed - (passed > 0f ? Deceleration * passed * passed / 2f : 0f));
            if (top > -Depth) target += way * (SpeedAlong * passed);
            return new Pose(target + Vector3.up * (top - height / 2f), Quaternion.LookRotation(way) * Quaternion.Euler(Degrees, 0f, 0f));
        }

        protected override bool CanBeHitAt(double seconds) => SecondsSinceLanding(seconds) is >= 0f and < SecondsAboveRoad;

        float SecondsSinceLanding(double seconds) => Fort.SecondsSinceShot(shot, seconds) - Fort.SecondsOfFlight;

        // Below the road it goes back to where it bursts out.
        protected override bool JumpsBetween(double from, double to) =>
            Vector3.ProjectOnPlane(PoseAt(from).position - PoseAt(to).position, Vector3.up).magnitude > FarthestInStep;
    }
}
