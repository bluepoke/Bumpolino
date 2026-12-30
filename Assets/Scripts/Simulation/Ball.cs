using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// The huge ball in Autoball. It is no Obstacle, so hitting it is never a Bump or a Crash. All that matters of it lives in its
    /// Rigidbody, so that a step can be repeated from an earlier state (see ADR 0001). Only the Host counts what happens to it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class Ball : MonoBehaviour
    {
        // rad/s. Unity allows far less, which would let it slide instead of roll.
        const float FastestSpin = 60f;

        // m/s. Vehicles that squeeze it between them would shoot it far away, and on every PC in another direction.
        const float Fastest = 32f;

        // m/s. Vehicles are lower than its middle and lift it whenever they hit it.
        const float FastestLift = 8f;

        // m that it has to get away from a place, or else it is stuck there.
        const float MetresToGetFree = 1f;

        [SerializeField, Tooltip("Takes its place in a network game")] GameObject networkVersion;

        Rigidbody body;
        SphereCollider shape;
        Vector3 placeToGetAwayFrom;
        bool isUntouched = true;

        /// <summary>It and a Vehicle are touching. Raised in every step, as long as they do.</summary>
        public event Action<Vehicle> Touched;

        public GameObject NetworkVersion => networkVersion;

        public Rigidbody Body => body;

        /// <summary>m</summary>
        public float Radius => shape.radius * transform.localScale.x;

        /// <summary>For how long it has hardly moved. 0 as long as nobody has touched it since it was put there.</summary>
        public float SecondsStanding { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            shape = GetComponent<SphereCollider>();
            body.maxAngularVelocity = FastestSpin;
            body.maxLinearVelocity = Fastest;
            placeToGetAwayFrom = transform.position;
        }

        /// <summary>Puts it there at rest.</summary>
        /// <param name="ground">Below it.</param>
        /// <param name="height">m from the ground to its lower edge.</param>
        public void PlaceAt(Vector3 ground, float height)
        {
            var place = ground + Vector3.up * (Radius + height);
            transform.SetPositionAndRotation(place, Quaternion.identity);
            body.position = place;
            body.rotation = Quaternion.identity;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            StandAt(place);
            isUntouched = true;
        }

        /// <summary>Lets the time of a step pass.</summary>
        public void Step(float deltaTime)
        {
            if (isUntouched) return;
            SecondsStanding += deltaTime;
            if (Vector3.Distance(body.position, placeToGetAwayFrom) > MetresToGetFree) StandAt(body.position);
        }

        void StandAt(Vector3 place) => (placeToGetAwayFrom, SecondsStanding) = (place, 0f);

        void OnCollisionEnter(Collision collision) => Notice(collision);

        void OnCollisionStay(Collision collision) => Notice(collision);

        void Notice(Collision collision)
        {
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent<Vehicle>(out var vehicle)) return;
            isUntouched = false;
            var velocity = body.linearVelocity;
            if (velocity.y > FastestLift) body.linearVelocity = new Vector3(velocity.x, FastestLift, velocity.z);
            Touched?.Invoke(vehicle);
        }
    }
}
