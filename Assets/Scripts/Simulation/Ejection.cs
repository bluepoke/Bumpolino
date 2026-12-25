using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Where the Driver of a Vehicle is after a Crash. The Driver on foot is nothing that others could collide with.
    /// State, place and facing are all there is to know, so that a step can be repeated from an earlier one (see ADR 0001).
    /// </summary>
    public sealed class Ejection : MonoBehaviour
    {
        // m in front of the Vehicle where the Driver lands. The first one with ground below.
        static readonly float[] LandingPlaces = { 6.5f, 5f, 3.5f };

        // m from the middle of the Vehicle. The door is on the left.
        const float BesideVehicle = 1.8f;
        const float HalfLength = 2.3f;

        const float CloseEnough = 0.3f;
        const float HighestStep = 3f;
        const float DeepestGround = 12f;

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        Rigidbody body;
        bool isDecidedByHost;

        public EjectionState State { get; private set; }

        /// <summary>Where the Driver is going to land, or stands afterwards. Only matters while they are out.</summary>
        public Vector3 DriverPlace { get; private set; }

        /// <summary>Which way the Driver flies or looks, in degrees. Only matters while they are out.</summary>
        public float DriverFacing { get; private set; }

        void Awake() => body = GetComponent<Rigidbody>();

        /// <summary>Takes over how far it has got for the Host. From then on this PC starts no Ejection itself.</summary>
        public void Accept(EjectionState state, Vector3 driverPlace, float driverFacing)
        {
            isDecidedByHost = true;
            State = state;
            DriverPlace = driverPlace;
            DriverFacing = driverFacing;
        }

        /// <summary>Ejects the Driver if the impact is a Crash.</summary>
        /// <returns>Whether it was one.</returns>
        public bool TryBegin(Impact impact)
        {
            if (isDecidedByHost || !EjectionRules.IsCrash(State, impact)) return false;
            State = EjectionRules.Begin();
            DriverPlace = PlaceToLand();
            Face(DriverPlace - body.position);
            return true;
        }

        /// <summary>The Driver sits in the Vehicle at once if they were out.</summary>
        public void CutShort() => State = EjectionRules.CutShort(State);

        /// <summary>Lets the time of a step pass.</summary>
        public void Step(float deltaTime)
        {
            var hasReachedVehicle = State.Phase == EjectionPhase.RunningBack && Run(deltaTime);
            State = EjectionRules.Step(State, hasReachedVehicle, deltaTime);
        }

        /// <returns>Whether the Driver has arrived.</returns>
        bool Run(float deltaTime)
        {
            var door = InWorld(new Vector2(-BesideVehicle, 0f));
            var speed = EjectionRules.SpeedToRun(State, Distance(DriverPlace, door));
            var target = IsInFrontOrBehind(out var corner) ? corner : door;
            var next = Vector3.MoveTowards(DriverPlace, new Vector3(target.x, DriverPlace.y, target.z), speed * deltaTime);
            Face(next - DriverPlace);
            DriverPlace = GroundAt(next) ?? next;
            return Distance(DriverPlace, door) < CloseEnough;
        }

        /// <param name="corner">The one to run around on the way to the door.</param>
        bool IsInFrontOrBehind(out Vector3 corner)
        {
            var place = Quaternion.Inverse(Heading) * (DriverPlace - body.position);
            corner = InWorld(new Vector2(-BesideVehicle, Mathf.Sign(place.z) * HalfLength));
            return Mathf.Abs(place.z) > HalfLength && Distance(DriverPlace, corner) >= CloseEnough;
        }

        Vector3 PlaceToLand()
        {
            var rolling = WayWhileFlying();
            foreach (var metres in LandingPlaces)
                if (GroundAt(InWorld(new Vector2(0f, metres)) + rolling) is { } place) return place;
            foreach (var metres in LandingPlaces)
                if (GroundAt(InWorld(new Vector2(0f, metres))) is { } place) return place;
            return body.position;
        }

        /// <summary>How far the impact has the Vehicle roll meanwhile, so that it doesn't overtake its Driver. Bouncing back doesn't count.</summary>
        Vector3 WayWhileFlying()
        {
            var velocity = Quaternion.Inverse(Heading) * Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            velocity.z = Mathf.Max(0f, velocity.z);
            return Heading * velocity * EjectionRules.SecondsOfFlying;
        }

        void Face(Vector3 way)
        {
            if (new Vector2(way.x, way.z).sqrMagnitude > 0.0001f) DriverFacing = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        /// <summary>The way the Vehicle faces, as if it stood on level ground.</summary>
        Quaternion Heading
        {
            get
            {
                var forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
                return forward == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(forward);
            }
        }

        /// <param name="place">m to the right of the middle of the Vehicle and in front of it.</param>
        Vector3 InWorld(Vector2 place) => body.position + Heading * new Vector3(place.x, 0f, place.y);

        /// <summary>The highest ground there. Vehicles and Obstacles don't count.</summary>
        static Vector3? GroundAt(Vector3 place)
        {
            var count = Physics.RaycastNonAlloc(place + Vector3.up * HighestStep, Vector3.down, Hits, HighestStep + DeepestGround, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3? highest = null;
            for (var i = 0; i < count; i++)
                if (!Hits[i].rigidbody && !(highest?.y >= Hits[i].point.y)) highest = Hits[i].point;
            return highest;
        }

        static float Distance(Vector3 from, Vector3 to) => Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
    }
}
