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

        // m that the magnet reaches, and that it leaves between two Vehicles of the usual size, from middle to middle.
        internal const float ReachOfMagnet = 35f;
        const float RoomToLetGo = 5.2f;

        // It is of no use for less.
        const float LeastPull = 1.5f;

        // m/s that it pulls the Vehicle closer at the most, and that it allows at the end and more for each m that is left.
        const float FastestPull = 15f;
        const float SlowestPull = 2f;
        const float PullPerMetre = 1.2f;

        // m/s² that it adds until then.
        const float StrengthOfPull = 32f;

        // m around it that the scare horn is heard.
        public const float ReachOfHorn = 8f;

        static readonly List<PowerUps> AllThere = new List<PowerUps>();
        static readonly RaycastHit[] Between = new RaycastHit[16];

        [SerializeField, Tooltip("Dropped behind the Vehicle")] OilSlick oilSlick;

        Rigidbody body;
        Ejection ejection;
        Vehicle vehicle;
        Contest contest;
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

        /// <summary>The one that the magnet has pulled the Vehicle to in the last step. None most of the time.</summary>
        public Vehicle PulledTo { get; private set; }

        /// <summary>Whether its Player has asked for a Swap in the last step. The contest decides about that, and only on the Host.</summary>
        public bool WantsToSwap { get; private set; }

        /// <summary>Raised when the Player uses a Power-Up. Only where that is decided, so never on a PC that follows the Host.</summary>
        public event Action Used;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            ejection = GetComponent<Ejection>();
            vehicle = GetComponent<Vehicle>();
            contest = FindAnyObjectByType<Contest>();
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => AllThere.Clear();

        void OnEnable() => AllThere.Add(this);

        void OnDisable() => AllThere.Remove(this);

        /// <summary>Takes over what the Host knows. From then on this PC drops no oil slicks and sends no bees itself.</summary>
        public void Accept(PowerUpState state)
        {
            isDecidedByHost = true;
            State = state;
        }

        /// <summary>Takes a Power-Up out of a crate.</summary>
        /// <returns>False if there is no room for it or nobody to take it.</returns>
        public bool TryCollect(PowerUp found)
        {
            if (vehicle.IsOut || ejection.State.IsDriverOut || !PowerUpRules.HasRoom(State)) return false;
            State = PowerUpRules.Collect(State, found);
            return true;
        }

        /// <summary>The Vehicle has just swapped places as its Player wanted to.</summary>
        /// <param name="from">Where it was before.</param>
        internal void UseSwap(Vector3 from)
        {
            State = PowerUpRules.Swap(State, isUser: true, from.x, from.y, from.z);
            Used?.Invoke();
        }

        /// <summary>Another one has just swapped places with the Vehicle.</summary>
        /// <param name="from">Where it was before.</param>
        internal void TakeSwap(Vector3 from) => State = PowerUpRules.Swap(State, isUser: false, from.x, from.y, from.z);

        /// <summary>The Vehicle has driven into an oil slick.</summary>
        public void Slip() => State = PowerUpRules.Slip(State);

        /// <summary>The Vehicle was placed on the Track again.</summary>
        public void CalmDown() => State = PowerUpRules.AfterReset(State);

        /// <summary>The Vehicle is out of a Knockout.</summary>
        internal void LoseAll()
        {
            State = default;
            WantsToSwap = false;
        }

        /// <summary>Lets the time of a step pass.</summary>
        /// <param name="isButtonDown">Whether the Player holds the button for the Power-Up.</param>
        /// <param name="canUse">Whether the Driver is there and may drive.</param>
        public void Step(bool isButtonDown, bool canUse, float deltaTime)
        {
            ListenForHorns();
            var target = State.Carried switch
            {
                PowerUp.BoxingGlove => VehicleAhead(ReachOfGlove),
                PowerUp.Magnet => VehicleToPullTo(),
                PowerUp.BeeSwarm => FirstOne(),
                _ => null
            };
            var isUseful = State.Carried switch
            {
                PowerUp.JumpSpring => vehicle.CanPushOffGround,
                PowerUp.BoxingGlove or PowerUp.Magnet or PowerUp.BeeSwarm => (bool)target,
                // Is kept until the contest has decided.
                PowerUp.Swap => false,
                _ => true
            };
            WantsToSwap = State.Carried == PowerUp.Swap && isButtonDown && !State.IsButtonDown && canUse;
            PowerUp used;
            (State, used) = PowerUpRules.Step(State, isButtonDown, canUse, deltaTime, isUseful);
            if (used != PowerUp.None && !isDecidedByHost) Used?.Invoke();
            if (used == PowerUp.OilSlick && !isDecidedByHost) DropOilSlick();
            if (used == PowerUp.JumpSpring) Hop();
            if (used == PowerUp.BoxingGlove) Punch(target);
            // Only there, because on the other PCs the other Vehicle would forget it again when it takes its own step.
            if (used == PowerUp.BeeSwarm && !isDecidedByHost) target.State = PowerUpRules.SendBees(target.State, body.position.x, body.position.y, body.position.z);
            PulledTo = null;
            if (State.HasMagnet) Pull(deltaTime);
        }

        /// <summary>
        /// Everybody notices the scare horn of the others in their own step, instead of being told by its user. So every PC
        /// comes to the same result, also when it repeats steps.
        /// </summary>
        void ListenForHorns()
        {
            foreach (var other in All)
            {
                if (other == this || !PowerUpRules.HasJustSoundedHorn(other.State)) continue;
                var way = body.position - other.body.position;
                if (way.magnitude > ReachOfHorn || Bridge.IsBetweenLevels(way)) continue;
                State = PowerUpRules.Scare(State);
                if (!State.IsShielded) vehicle.TakeFright(Vector3.ProjectOnPlane(way, Vector3.up).normalized);
            }
        }

        /// <summary>Whoever the bees would fly to. None if that is the Vehicle itself, if nobody drives there, or as long as others are on their way there.</summary>
        internal PowerUps FirstOne()
        {
            var first = contest ? contest.First : null;
            return first && first != vehicle && !first.IsDriverless && first.GetComponent<PowerUps>() is var one && !one.State.AreBeesComing ? one : null;
        }

        /// <summary>Whoever it could swap places with right now.</summary>
        internal Vehicle OneToSwapWith() => contest ? contest.OneToSwapWith(vehicle) : null;

        /// <summary>The nearest one in front, unless it is so close that the magnet would let go at once.</summary>
        internal PowerUps VehicleToPullTo() => VehicleAhead(ReachOfMagnet) is { } target && RoomTo(target) > LeastPull ? target : null;

        /// <summary>m that are left until the magnet lets go.</summary>
        float RoomTo(PowerUps other) =>
            Vector3.ProjectOnPlane(other.body.position - body.position, Vector3.up).magnitude - RoomToLetGo * (vehicle.Size + other.vehicle.Size) / 2f;

        /// <summary>Slower and slower on the last few metres, so that it ends without a Bump.</summary>
        void Pull(float deltaTime)
        {
            if (VehicleAhead(ReachOfMagnet) is not { } target) return;
            var room = RoomTo(target);
            if (room <= 0f)
            {
                State = PowerUpRules.LetGo(State);
                return;
            }
            PulledTo = target.vehicle;
            var way = Vector3.ProjectOnPlane(target.body.position - body.position, Vector3.up).normalized;
            var approach = Vector3.Dot(body.linearVelocity - target.body.linearVelocity, way);
            var allowed = SlowestPull + PullPerMetre * room;
            var wanted = Mathf.Clamp(approach, Mathf.Min(FastestPull, allowed), allowed);
            var most = StrengthOfPull * deltaTime;
            body.AddForce(way * Mathf.Clamp(wanted - approach, -most, most), ForceMode.VelocityChange);
        }

        /// <summary>Always up to the same height, however the Vehicle bounces at the moment.</summary>
        void Hop() => body.AddForce(Vector3.up * (SpeedOfHop - body.linearVelocity.y), ForceMode.VelocityChange);

        /// <summary>The nearest one in front that has a Driver, whatever its position in the Race. None if it is out of reach or behind a wall.</summary>
        /// <param name="reach">m</param>
        internal PowerUps VehicleAhead(float reach = ReachOfGlove)
        {
            PowerUps nearest = null;
            var least = reach;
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
