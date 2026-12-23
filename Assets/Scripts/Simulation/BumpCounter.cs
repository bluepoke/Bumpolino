using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Notices when another Vehicle hits this one and lets the race rules decide whether that was a Bump.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class BumpCounter : MonoBehaviour
    {
        Vehicle vehicle;
        BumpState state;
        bool isDecidedByHost;
        int bumpsBeforeSeen;

        /// <summary>How often this Vehicle was Bumped. Only ever grows.</summary>
        public int BumpsTaken => state.BumpsTaken;

        /// <summary>Leaves out the Bumps from before this PC knew the Vehicle, because it joined later.</summary>
        public int BumpsSeenHere => state.BumpsTaken - bumpsBeforeSeen;

        void Awake() => vehicle = GetComponent<Vehicle>();

        /// <summary>Takes over what the Host has decided. From then on this PC decides nothing itself.</summary>
        public void Accept(int bumpsTaken)
        {
            if (!isDecidedByHost) bumpsBeforeSeen = bumpsTaken;
            isDecidedByHost = true;
            state.BumpsTaken = bumpsTaken;
        }

        /// <summary>Lets the time of a step pass.</summary>
        public void Step(float deltaTime) => Judge(null, deltaTime);

        // Each impact is judged on its own, so that a light touch can't hide a Bump in the same step.
        void OnCollisionEnter(Collision collision)
        {
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent<Vehicle>(out var other)) return;

            var contact = collision.GetContact(0);
            Judge(new Impact(
                ownSpeed: -Vector3.Dot(vehicle.VelocityBeforeStep(contact.point), contact.normal),
                othersSpeed: Vector3.Dot(other.VelocityBeforeStep(contact.point), contact.normal)), 0f);
        }

        void Judge(Impact? impact, float seconds)
        {
            if (!isDecidedByHost) state = BumpRules.Step(state, impact, seconds);
        }
    }
}
