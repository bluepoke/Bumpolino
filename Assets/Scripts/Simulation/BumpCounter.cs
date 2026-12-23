using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Notices when another Vehicle hits this one and lets the race rules decide whether that was a Bump.</summary>
    public sealed class BumpCounter : MonoBehaviour
    {
        BumpState state;
        Impact? impact;
        bool isDecidedByHost;

        /// <summary>How often this Vehicle was Bumped. Only ever grows.</summary>
        public int BumpsTaken => state.BumpsTaken;

        /// <summary>Takes over what the Host has decided. From then on this PC decides nothing itself.</summary>
        public void Accept(int bumpsTaken)
        {
            isDecidedByHost = true;
            state.BumpsTaken = bumpsTaken;
        }

        /// <summary>Judges what has happened since the last step.</summary>
        public void Step(float deltaTime)
        {
            if (!isDecidedByHost) state = BumpRules.Step(state, impact, deltaTime);
            impact = null;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent<Vehicle>(out var other)) return;

            var awayFromOther = collision.GetContact(0).normal;
            var hit = new Impact(
                ownSpeed: -Vector3.Dot(GetComponent<Vehicle>().VelocityBeforeStep, awayFromOther),
                othersSpeed: Vector3.Dot(other.VelocityBeforeStep, awayFromOther));
            // When several hit at once, the one that drove into this Vehicle fastest is to blame.
            if (!(impact is { } last) || hit.OthersSpeed > last.OthersSpeed) impact = hit;
        }
    }
}
