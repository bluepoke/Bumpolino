using System;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Notices when the Vehicle hits something and lets the race rules decide whether that was a Bump or a Crash.</summary>
    [RequireComponent(typeof(Vehicle), typeof(Ejection), typeof(PowerUps))]
    public sealed class BumpCounter : MonoBehaviour
    {
        // m/s. Harder than the weakest Bump, whatever the Vehicles do.
        const float SpeedOfGlove = 12f;

        Vehicle vehicle;
        PowerUps powerUps;
        Ejection ejection;
        BumpState state;
        bool isDecidedByHost;
        int bumpsBeforeSeen;

        /// <summary>Raised for everything the Vehicle touches, however lightly. Not in a step that is repeated.</summary>
        public event Action<Hit> HitSomething;

        /// <summary>Raised when this Vehicle was Bumped, with the one that caused it. Only where that is decided, so never on a PC that follows the Host.</summary>
        public event Action<Vehicle> Bumped;

        /// <summary>
        /// Raised like <see cref="Bumped"/> when the Driver was ejected by a Crash. Nobody has caused one into an Obstacle or
        /// one of whoever rammed the other, so there it comes with null. How hard it was is in the state of the Ejection.
        /// </summary>
        public event Action<Vehicle> Crashed;

        /// <summary>Whether the current step only corrects a prediction.</summary>
        public bool IsStepRepeated { get; set; }

        /// <summary>How often this Vehicle was Bumped. Only ever grows.</summary>
        public int BumpsTaken => state.BumpsTaken;

        /// <summary>Leaves out the Bumps from before this PC knew the Vehicle, because it joined later.</summary>
        public int BumpsSeenHere => state.BumpsTaken - bumpsBeforeSeen;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            powerUps = GetComponent<PowerUps>();
            ejection = GetComponent<Ejection>();
        }

        /// <summary>Takes over what the Host has decided. From then on this PC decides nothing itself.</summary>
        public void Accept(int bumpsTaken)
        {
            if (!isDecidedByHost) bumpsBeforeSeen = bumpsTaken;
            isDecidedByHost = true;
            state.BumpsTaken = bumpsTaken;
        }

        /// <summary>Lets the time of a step pass.</summary>
        public void Step(float deltaTime) => Judge(null, deltaTime);

        /// <summary>Was hit by a boxing glove, which counts as a Bump.</summary>
        /// <param name="cause">The one that used it.</param>
        public void TakePunch(Vehicle cause) => Judge(new Impact(0f, SpeedOfGlove), 0f, cause);

        // Each impact is judged on its own, so that a light touch can't hide a Bump in the same step.
        void OnCollisionEnter(Collision collision)
        {
            var hit = collision.rigidbody;
            var contact = collision.GetContact(0);
            if (!IsStepRepeated) HitSomething?.Invoke(new Hit(hit, contact.point, contact.normal, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal))));
            if (!hit || powerUps.State.IsShielded) return;

            var ownSpeed = -Vector3.Dot(vehicle.VelocityBeforeStep(contact.point), contact.normal);
            if (hit.TryGetComponent<Vehicle>(out var other))
            {
                var othersSpeed = Vector3.Dot(other.VelocityBeforeStep(contact.point), contact.normal);
                var impact = new Impact(ownSpeed, othersSpeed, ShareOfWeight(other));
                // Nobody is left to swear after a Crash. Who was ejected a moment ago swears instead, however violent it was.
                if (!TryCrash(impact, BumpRules.HasRammed(impact) ? null : other) && !ejection.State.IsDriverOut) Judge(impact, 0f, other);
            }
            // Loose Obstacles give way.
            else if (hit.TryGetComponent<Obstacle>(out var obstacle) && obstacle is not LooseObstacle)
                TryCrash(new Impact(ownSpeed, Vector3.Dot(hit.GetPointVelocity(contact.point), contact.normal), othersShareOfWeight: 1f), null);
        }

        /// <param name="cause">None for an Obstacle, and for whoever rammed the other.</param>
        /// <returns>Whether it was one.</returns>
        bool TryCrash(Impact impact, Vehicle cause)
        {
            if (!ejection.TryBegin(impact)) return false;
            Crashed?.Invoke(cause);
            return true;
        }

        /// <summary>Without what a shield adds, so that it ejects nobody else.</summary>
        float ShareOfWeight(Vehicle other) => other.Weight / (other.Weight + vehicle.Weight);

        /// <param name="cause">The one that the impact came from, if there was any.</param>
        void Judge(Impact? impact, float seconds, Vehicle cause = null)
        {
            if (isDecidedByHost) return;
            var bumpsBefore = state.BumpsTaken;
            state = BumpRules.Step(state, impact, seconds);
            if (state.BumpsTaken > bumpsBefore) Bumped?.Invoke(cause);
        }

        /// <summary>How the Vehicle has touched something.</summary>
        public readonly struct Hit
        {
            const float SteepestGround = 45f;

            /// <summary>None if it never moves.</summary>
            public readonly Rigidbody Other;

            public readonly Vector3 Point;

            /// <summary>Points away from the other.</summary>
            public readonly Vector3 Normal;

            /// <summary>m/s at which they came together.</summary>
            public readonly float Speed;

            /// <summary>Whether it only came down on the ground, as after a flight.</summary>
            public bool IsOnGround => !Other && Vector3.Angle(Normal, Vector3.up) < SteepestGround;

            /// <summary>Neither the ground nor anything that gives way, such as a Loose Obstacle or the Ball.</summary>
            public bool IsHard => Other
                ? Other.TryGetComponent<Vehicle>(out _) || Other.TryGetComponent<Obstacle>(out var obstacle) && obstacle is not LooseObstacle
                : !IsOnGround;

            public Hit(Rigidbody other, Vector3 point, Vector3 normal, float speed) => (Other, Point, Normal, Speed) = (other, point, normal, speed);
        }
    }
}
