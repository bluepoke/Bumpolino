using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A fort with cannons that fire at places on the road, over and over in the same rhythm. Everything about it depends on
    /// nothing but the time.
    /// </summary>
    public sealed class Fort : MonoBehaviour
    {
        // More than 1 lets a ball get slower on its way, so that it comes down steeply.
        const float Slowing = 1.4f;

        [SerializeField] Track track;
        [SerializeField] Shot[] shots = { };
        [SerializeField, Min(1f), Tooltip("Until each cannon fires again")] float secondsOfRound = 8f;
        [SerializeField, Min(0.1f), Tooltip("From the cannon to the road")] float secondsOfFlight = 2.4f;
        [SerializeField, Min(0f), Tooltip("m that a ball rises above the straight way to its target")] float heightOfFlight = 9f;

        public int ShotCount => shots.Length;
        public float SecondsOfRound => secondsOfRound;
        public float SecondsOfFlight => secondsOfFlight;

        /// <summary>The place on the road that a shot is aimed at.</summary>
        public Pose TargetOf(int shot) => track.PoseAt(shots[shot].metres, shots[shot].beside);

        /// <summary>Where a Cannonball leaves the cannon.</summary>
        public Vector3 MuzzleOf(int shot) => shots[shot].muzzle.position;

        /// <summary>Since the cannon has fired last, negative before its first shot.</summary>
        /// <param name="seconds">Since the light turned green.</param>
        public float SecondsSinceShot(int shot, double seconds)
        {
            var passed = seconds - shots[shot].firesAfter;
            return (float)(passed < 0d ? passed : passed % secondsOfRound);
        }

        /// <summary>Where a Cannonball is on its way, from 0 at the cannon to 1 on the road.</summary>
        public Vector3 PlaceOfCannonball(int shot, float share) =>
            Vector3.Lerp(MuzzleOf(shot), TargetOf(shot).position, 1f - Mathf.Pow(1f - share, Slowing)) + Vector3.up * (4f * heightOfFlight * share * (1f - share));

        [Serializable]
        struct Shot
        {
            [Tooltip("Where the ball leaves the cannon")] public Transform muzzle;
            [Tooltip("m along the road where it lands")] public float metres;
            [Tooltip("m from the middle of the road, positive to the right")] public float beside;
            [Tooltip("s after the light turns green for the first time")] public float firesAfter;
        }
    }
}
