using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A wreck that hangs from a crane, which swings it through the Arena and back just above the ground. It rests at both
    /// ends for a moment, where it also sets off.
    /// </summary>
    public sealed class SwingingWreck : TimedObstacle
    {
        [SerializeField, Tooltip("Where the mast of the crane stands")] Vector3 mast = new Vector3(0f, 0f, 44f);
        [SerializeField, Tooltip("Which way the middle of the swing is from the mast, in degrees")] float middle = 180f;
        [SerializeField, Min(0f), Tooltip("m from the mast")] float reach = 24f;
        [SerializeField, Range(0f, 90f), Tooltip("Degrees to either side of the middle")] float swing = 40f;
        [SerializeField, Min(0f), Tooltip("m from the ground to its middle")] float height = 0.9f;
        [SerializeField, Min(0.1f), Tooltip("From one side to the other")] float secondsOfSwing = 4.5f;
        [SerializeField, Min(0f), Tooltip("At either side")] float secondsOfRest = 1.5f;

        /// <summary>From one side to the other and back, with the rests.</summary>
        public float SecondsOfRound => 2f * (secondsOfSwing + secondsOfRest);

        public override Pose PoseAt(double seconds)
        {
            var passed = (float)(seconds % SecondsOfRound);
            var isOnWayBack = passed >= SecondsOfRound / 2f;
            if (isOnWayBack) passed -= SecondsOfRound / 2f;
            var share = Mathf.Cos(Mathf.Clamp01((passed - secondsOfRest) / secondsOfSwing) * Mathf.PI);
            return PoseAt(isOnWayBack ? -share : share);
        }

        /// <param name="share">Of the swing, from -1 at one end to 1 at the other.</param>
        public Pose PoseAt(float share)
        {
            var heading = Quaternion.Euler(0f, middle + swing * share, 0f);
            // Across the jib, so that it comes along with its front or its back.
            return new Pose(mast + heading * Vector3.forward * reach + Vector3.up * height, heading * Quaternion.Euler(0f, 90f, 0f));
        }
    }
}
