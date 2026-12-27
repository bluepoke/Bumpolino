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
        // m in front of the Vehicle where the Driver comes to rest. The first one with ground below.
        static readonly float[] LandingPlaces = { 6.5f, 5f, 3.5f };

        // m that a Driver needs in front of a wall.
        const float RoomToWall = 0.5f;

        // m of water. A Driver can still get up in a ford.
        const float Deepest = 0.4f;

        // m from the middle of the Vehicle. The door is on the left.
        const float BesideVehicle = 1.8f;
        const float HalfLength = 2.3f;

        const float CloseEnough = 0.3f;

        Rigidbody body;
        bool isDecidedByHost;

        public EjectionState State { get; private set; }

        /// <summary>Where the Driver is going to come to rest and get up, or stands afterwards. Only matters while they are out.</summary>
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
            State = EjectionRules.Begin(impact);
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
            // Doesn't fall off a Bridge.
            DriverPlace = GroundAt(next) is { } ground && !Bridge.IsBetweenLevels(ground - DriverPlace) ? ground : next;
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
            var below = GroundAt(body.position) ?? body.position;
            foreach (var metres in LandingPlaces)
                if (DryGroundAt(InWorld(new Vector2(0f, metres)) + rolling) is { } place && CanFlyTo(place)) return place;
            foreach (var metres in LandingPlaces)
                if (DryGroundAt(InWorld(new Vector2(0f, metres))) is { } place && CanFlyTo(place)) return place;
            return body.position;

            bool CanFlyTo(Vector3 place) => !Bridge.IsBetweenLevels(place - below) && !Ground.IsWallBetween(below, place + (place - below).normalized * RoomToWall);
        }

        /// <summary>How far the impact has the Vehicle roll meanwhile, so that it doesn't overtake its Driver in the air. Bouncing back doesn't count.</summary>
        Vector3 WayWhileFlying()
        {
            var velocity = Quaternion.Inverse(Heading) * Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            velocity.z = Mathf.Max(0f, velocity.z);
            return Heading * velocity * EjectionRules.SecondsInAir;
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

        static Vector3? GroundAt(Vector3 place) => Ground.At(place)?.point;

        static Vector3? DryGroundAt(Vector3 place) =>
            Ground.At(place) is { } ground && !(ground.collider.TryGetComponent<TrackSurface>(out var surface) && surface.DepthAt(ground.point) > Deepest) ? ground.point : null;

        static float Distance(Vector3 from, Vector3 to) => Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
    }
}
