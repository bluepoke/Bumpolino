using System;
using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// The Power-Up that a Vehicle carries and those that have an effect on it. The state is all there is to know,
    /// so that a step can be repeated from an earlier one (see ADR 0001).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Ejection), typeof(Vehicle))]
    public sealed class PowerUps : MonoBehaviour
    {
        // m behind the middle of the Vehicle, clear of its own wheels.
        const float BehindVehicle = 4.6f;

        // m/s. Enough to clear another Vehicle.
        const float SpeedOfHop = 10.5f;

        // m, and degrees to each side, that the boxing glove reaches.
        const float ReachOfGlove = 18f;
        const float AngleOfReach = 35f;

        static readonly List<PowerUps> AllThere = new List<PowerUps>();
        static readonly RaycastHit[] Between = new RaycastHit[16];

        [SerializeField, Tooltip("Dropped behind the Vehicle")] OilSlick oilSlick;

        Rigidbody body;
        Ejection ejection;
        Vehicle vehicle;
        bool isDecidedByHost;

        /// <summary>Of all Vehicles that are there and not out of a Knockout.</summary>
        internal static IEnumerable<PowerUps> All
        {
            get
            {
                foreach (var one in AllThere)
                    if (!one.vehicle.IsOut) yield return one;
            }
        }

        /// <summary>How long a Vehicle flies after a hop on level ground.</summary>
        internal static float SecondsOfHop => 2f * SpeedOfHop / -Physics.gravity.y;

        public PowerUpState State { get; private set; }

        /// <summary>Raised when the Player uses a Power-Up. Only where that is decided, so never on a PC that follows the Host.</summary>
        public event Action Used;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            ejection = GetComponent<Ejection>();
            vehicle = GetComponent<Vehicle>();
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => AllThere.Clear();

        void OnEnable() => AllThere.Add(this);

        void OnDisable() => AllThere.Remove(this);

        /// <summary>Takes over what the Host knows. From then on this PC drops no oil slicks itself.</summary>
        public void Accept(PowerUpState state)
        {
            isDecidedByHost = true;
            State = state;
        }

        /// <summary>Takes a Power-Up out of a crate.</summary>
        /// <returns>False if there is no room for it or nobody to take it.</returns>
        public bool TryCollect(PowerUp found)
        {
            if (ejection.State.IsDriverOut || !PowerUpRules.HasRoom(State)) return false;
            State = PowerUpRules.Collect(State, found);
            return true;
        }

        /// <summary>The Vehicle has driven into an oil slick.</summary>
        public void Slip() => State = PowerUpRules.Slip(State);

        /// <summary>The Vehicle was placed on the Track again.</summary>
        public void CalmDown() => State = PowerUpRules.AfterReset(State);

        /// <summary>The Vehicle is out of a Knockout.</summary>
        internal void LoseAll() => State = default;

        /// <summary>Lets the time of a step pass.</summary>
        /// <param name="isButtonDown">Whether the Player holds the button for the Power-Up.</param>
        /// <param name="canUse">Whether the Driver is there and may drive.</param>
        public void Step(bool isButtonDown, bool canUse, float deltaTime)
        {
            var target = State.Carried == PowerUp.BoxingGlove ? VehicleAhead() : null;
            var isUseful = State.Carried switch
            {
                PowerUp.JumpSpring => vehicle.CanPushOffGround,
                PowerUp.BoxingGlove => (bool)target,
                _ => true
            };
            PowerUp used;
            (State, used) = PowerUpRules.Step(State, isButtonDown, canUse, deltaTime, isUseful);
            if (used != PowerUp.None && !isDecidedByHost) Used?.Invoke();
            if (used == PowerUp.OilSlick && !isDecidedByHost) DropOilSlick();
            if (used == PowerUp.JumpSpring) Hop();
            if (used == PowerUp.BoxingGlove) Punch(target);
        }

        /// <summary>Always up to the same height, however the Vehicle bounces at the moment.</summary>
        void Hop() => body.AddForce(Vector3.up * (SpeedOfHop - body.linearVelocity.y), ForceMode.VelocityChange);

        /// <summary>The nearest one in front that has a Driver, whatever its position in the Race. None if it is out of reach or behind a wall.</summary>
        internal PowerUps VehicleAhead()
        {
            PowerUps nearest = null;
            var least = ReachOfGlove;
            foreach (var other in All)
            {
                var way = other.body.position - body.position;
                if (other == this || other.ejection.State.IsDriverOut || way.magnitude >= least) continue;
                if (Vector3.Angle(body.rotation * Vector3.forward, way) > AngleOfReach || IsBlocked(way)) continue;
                nearest = other;
                least = way.magnitude;
            }
            return nearest;
        }

        /// <summary>Whether the ground, a wall or something else that doesn't give way is in between.</summary>
        bool IsBlocked(Vector3 way)
        {
            var count = Physics.RaycastNonAlloc(body.position, way, Between, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (Between[i].rigidbody is not { } thing || thing.isKinematic && !thing.GetComponent<Vehicle>()) return true;
            return false;
        }

        void Punch(PowerUps target)
        {
            var way = Quaternion.Inverse(body.rotation) * (target.body.position - body.position);
            var state = State;
            (state.PunchAside, state.PunchAhead) = (way.x, way.z);
            State = state;
            if (!target.State.IsShielded) target.vehicle.TakePunch(body.rotation * (way.x < 0f ? Vector3.left : Vector3.right), vehicle);
        }

        void DropOilSlick()
        {
            var forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;
            if (Ground.At(body.position - forward * (BehindVehicle * vehicle.Size)) is not { } ground) return;
            Instantiate(oilSlick, ground.point, Quaternion.FromToRotation(Vector3.up, ground.normal));
        }
    }
}
