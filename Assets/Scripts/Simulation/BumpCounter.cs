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
        public void TakePunch() => Judge(new Impact(0f, SpeedOfGlove), 0f);

        // Each impact is judged on its own, so that a light touch can't hide a Bump in the same step.
        void OnCollisionEnter(Collision collision)
        {
            var hit = collision.rigidbody;
            if (!hit || powerUps.State.IsShielded) return;

            var contact = collision.GetContact(0);
            var ownSpeed = -Vector3.Dot(vehicle.VelocityBeforeStep(contact.point), contact.normal);
            if (hit.TryGetComponent<Vehicle>(out var other))
            {
                var othersSpeed = Vector3.Dot(other.VelocityBeforeStep(contact.point), contact.normal);
                var impact = new Impact(ownSpeed, othersSpeed, ShareOfWeight(other));
                // Nobody is left to swear after a Crash. Who was ejected a moment ago swears instead, however violent it was.
                if (!ejection.TryBegin(impact) && !ejection.State.IsDriverOut) Judge(impact, 0f);
            }
            // Loose Obstacles give way.
            else if (hit.TryGetComponent<Obstacle>(out var obstacle) && obstacle is not LooseObstacle)
                ejection.TryBegin(new Impact(ownSpeed, Vector3.Dot(hit.GetPointVelocity(contact.point), contact.normal), othersShareOfWeight: 1f));
        }

        /// <summary>Without what a shield adds, so that it ejects nobody else.</summary>
        float ShareOfWeight(Vehicle other) => other.Weight / (other.Weight + vehicle.Weight);

        void Judge(Impact? impact, float seconds)
        {
            if (!isDecidedByHost) state = BumpRules.Step(state, impact, seconds);
        }
    }
}
