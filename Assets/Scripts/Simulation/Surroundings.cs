using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>What a Bot notices around its Vehicle, and how it gets around what stands in its way.</summary>
    sealed class Surroundings
    {
        /// <summary>m from the middle of a Vehicle to that of what it passes.</summary>
        public const float RoomToPass = 2.9f;

        /// <summary>m/s</summary>
        public const float SlowerIsStanding = 1f;

        /// <summary>m/s. Faster than it pushes a standing Vehicle along, which leads nowhere either.</summary>
        public const float SlowerIsPushing = 1.8f;

        /// <summary>What a Bot counts on in a bend.</summary>
        public const float SafeShareOfGrip = 0.85f;

        // m between the middle of the Vehicle and the side of what it passes.
        const float RoomBesideScenery = 1.7f;

        // m from the middle of an Obstacle to its end that it may have without needing more room.
        internal const float HalfOfUsual = 1.5f;
        const float MetresToSeeFixed = 20f;

        static readonly Collider[] Found = new Collider[64];

        readonly Rigidbody body;
        readonly HashSet<Rigidbody> others = new HashSet<Rigidbody>();
        readonly List<Collider> scenery = new List<Collider>();

        public Surroundings(Rigidbody body) => this.body = body;

        /// <summary>The other Vehicles and the Obstacles that it has noticed when it last looked around.</summary>
        public HashSet<Rigidbody> Others => others;

        /// <summary>Notes the other Vehicles and all Obstacles on the same level within some metres, and the Scenery apart from them because it is never on the road.</summary>
        public void LookAround(float metres)
        {
            others.Clear();
            scenery.Clear();
            var count = Physics.OverlapSphereNonAlloc(body.position, metres, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!(Found[i].attachedRigidbody is { } other) || other == body || Bridge.IsBetweenLevels(other.position - body.position)) continue;
                if (other.isKinematic && !other.GetComponent<Obstacle>() && !other.GetComponent<Vehicle>()) scenery.Add(Found[i]);
                else others.Add(other);
            }
        }

        /// <summary>Where another one is, as seen from this Vehicle.</summary>
        public Vector3 OffsetOf(Rigidbody other) => Quaternion.Inverse(body.rotation) * (other.position - body.position);

        /// <summary>
        /// The place itself, or one beside a fixed Obstacle or Scenery that stands between it and the Vehicle. There is one if the
        /// Vehicle comes from beside the road or has just backed out.
        /// </summary>
        public Vector3 AroundWhatStands(Vector3 place)
        {
            var way = Vector3.ProjectOnPlane(place - body.position, Vector3.up);
            var ahead = way.normalized;
            var right = Vector3.Cross(Vector3.up, ahead);
            LookAround(Mathf.Min(way.magnitude, MetresToSeeFixed));
            Rigidbody nearestOne = null;
            foreach (var other in others)
            {
                var offset = other.position - body.position;
                var isStanding = other.isKinematic && other.linearVelocity.magnitude < SlowerIsStanding;
                if (isStanding && Vector3.Dot(offset, ahead) > 0f && Mathf.Abs(Vector3.Dot(offset, right)) < RoomToPassBy(other, right) && (!nearestOne || DistanceTo(other.position) < DistanceTo(nearestOne.position))) nearestOne = other;
            }
            var metres = nearestOne ? Vector3.Dot(nearestOne.position - body.position, ahead) : way.magnitude;
            if (BesideScenery(ahead, right, metres) is { } beside) return beside;
            if (!nearestOne) return place;
            var side = Vector3.Dot(nearestOne.position - body.position, right) > 0f ? -1f : 1f;
            return nearestOne.position + right * side * RoomToPassBy(nearestOne, right);
        }

        /// <summary>m from the middle of a Vehicle to that of something fixed, which can be longer than a Vehicle is wide.</summary>
        static float RoomToPassBy(Rigidbody other, Vector3 right) =>
            other.TryGetComponent<Collider>(out var shape) ? RoomToPass + Mathf.Max(0f, HalfOf(shape.bounds, right) - HalfOfUsual) : RoomToPass;

        /// <summary>A place beside the first Scenery on the way within some metres, or null if there is none. It can be far wider than an Obstacle.</summary>
        Vector3? BesideScenery(Vector3 ahead, Vector3 right, float metres)
        {
            Vector3? place = null;
            foreach (var part in scenery)
            {
                var bounds = part.bounds;
                var middle = bounds.center - body.position;
                var (along, across) = (Vector3.Dot(middle, ahead), Vector3.Dot(middle, right));
                var front = along - HalfOf(bounds, ahead);
                var reach = HalfOf(bounds, right) + RoomBesideScenery;
                if (front >= metres || along + HalfOf(bounds, ahead) < 0f || Mathf.Abs(across) >= reach) continue;
                metres = front;
                var side = across > 0f ? -1f : 1f;
                place = body.position + ahead * Mathf.Max(front, RoomBesideScenery) + right * (across + side * reach);
            }
            return place;
        }

        /// <summary>How far it reaches from its middle in a direction.</summary>
        static float HalfOf(Bounds bounds, Vector3 direction) =>
            Mathf.Abs(bounds.extents.x * direction.x) + Mathf.Abs(bounds.extents.z * direction.z);

        float DistanceTo(Vector3 place) => Vector3.Distance(place, body.position);
    }
}
