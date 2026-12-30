using System;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Arcade driving model on four sprung wheels. All state that matters for driving lives in the
    /// Rigidbody, the Ejection and the Power-Ups, so that a step can be repeated from an earlier state (see ADR 0001).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(BumpCounter), typeof(Ejection))]
    [RequireComponent(typeof(PowerUps))]
    public sealed class Vehicle : MonoBehaviour
    {
        const float SuspensionLength = 0.9f;
        const float RestCompression = 0.25f;
        const float SuspensionDamping = 13f;
        const float CoastingDeceleration = 4f;
        const float BrakingFactor = 2f;
        const float ReverseSpeedFactor = 0.35f;
        const float TightestTurnRadius = 3.5f;
        const float OversteerRate = 2.4f;
        const float DriftAngleTimesGrip = 1180f;
        const float WidestDriftAngle = 50f;
        const float HandbrakeDeceleration = 10f;
        const float HandbrakeGripFactor = 0.35f;
        const float HandbrakeTurnRadius = 2.2f;
        const float HandbrakeOversteerRate = 3f;
        const float HandbrakeDriftAngle = 15f;
        const float PuddleSpeedFactor = 0.7f;
        const float PuddleGripFactor = 0.35f;
        const float SlowingGroundDeceleration = 15f;
        const float OverturnedAngle = 45f;
        const float LeastThrottleToDrive = 0.25f;
        const float BoostedSpeedFactor = 1.25f;
        const float BoostedAccelerationFactor = 1.6f;
        internal const float TurboSpeedFactor = 1.35f;
        const float TurboAccelerationFactor = 2f;
        const float ShieldedWeightFactor = 8f;
        const float GiantWeightFactor = 2.5f;
        // m/s
        const float PunchSideways = 11f;
        const float PunchUpwards = 4f;
        const float ShareOfSpeedLostToPunch = 0.4f;
        const float FrightSideways = 7.5f;
        const float FrightUpwards = 3.5f;
        const float SlippingGripFactor = 0.3f;
        const float SlippingAccelerationFactor = 0.5f;
        const float SlippingSteerFactor = 0.3f;
        const float SwervesPerSecond = 1.6f;
        const float QuickBuzz = 0.4f;
        const float QuickBuzzesPerSecond = 1.3f;
        const float SlowBuzz = 0.12f;
        const float SlowBuzzesPerSecond = 0.5f;
        const float LimpingSpeedFactor = 0.3f;
        const float LimpingAccelerationFactor = 0.4f;
        const float TurnInRate = 12f;
        const float ReferenceWeight = 1000f;
        const float LevellingStrength = 60f;
        const float LevellingDamping = 9f;

        // m from its middle to its farthest corner, and how far it may reach into something that it only touches.
        const float Radius = 2.4f;
        const float DeepestTouch = 0.08f;

        static readonly Vector3 CentreOfMass = new Vector3(0f, -0.3f, 0f);
        static readonly Collider[] Found = new Collider[64];

        [SerializeField] VehicleModel model;
        [SerializeField, Tooltip("Suspension mounts: front left, front right, rear left, rear right")]
        Transform[] wheelMounts;

        Rigidbody body;
        BumpCounter bumps;
        Ejection ejection;
        PowerUps powerUps;
        Collider[] colliders;
        VehicleStats givenStats;
        Vector3[] wheelContactPoints;
        Vector3 velocityBeforeStep;
        Vector3 turningBeforeStep;
        float? secondsOut;

        /// <summary>What kind of Vehicle it is. To be settled before it drives.</summary>
        public VehicleModel Model
        {
            get => model;
            set
            {
                model = value;
                givenStats = null;
                ModelChanged?.Invoke();
            }
        }

        public event Action ModelChanged;

        /// <summary>Those of its Vehicle Model unless others were given.</summary>
        public VehicleStats Stats { get => givenStats ? givenStats : model.Stats; set => givenStats = value; }

        /// <summary>How many times as large as usual it is.</summary>
        public float Size => PowerUpRules.SizeOf(powerUps.State);

        /// <summary>kg. Without what a shield adds.</summary>
        public float Weight => Stats.weight * Mathf.Lerp(1f, GiantWeightFactor, PowerUpRules.ShareOfGiant(powerUps.State));

        /// <summary>m/s along the direction the Vehicle is facing, negative when reversing.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);

        float TopSpeedOnRoad => Stats.topSpeed * (IsLimping ? LimpingSpeedFactor : IsBoosted ? BoostedSpeedFactor : 1f) * (powerUps.State.HasTurbo ? TurboSpeedFactor : 1f);

        float Acceleration => Stats.acceleration * (IsLimping ? LimpingAccelerationFactor : IsBoosted ? BoostedAccelerationFactor : 1f)
            * (powerUps.State.HasTurbo ? TurboAccelerationFactor : 1f) * (powerUps.State.IsSlipping ? SlippingAccelerationFactor : 1f);

        /// <summary>
        /// How a place on the Vehicle moved before the last physics step, so also before an impact in it. Includes
        /// turning, because a tail that swings around can hit hard too.
        /// </summary>
        public Vector3 VelocityBeforeStep(Vector3 place) =>
            velocityBeforeStep + Vector3.Cross(turningBeforeStep, place - body.worldCenterOfMass);

        /// <summary>
        /// How long ago it was thrown out of a Knockout. Null as long as it is in. Whoever is out stays where that has happened, but
        /// nothing collides with it, it is not to be seen, and what its Player wants no longer moves it.
        /// </summary>
        public float? SecondsOut
        {
            get => secondsOut;
            internal set
            {
                var wasOut = IsOut;
                secondsOut = value;
                if (IsOut == wasOut) return;
                // Not kinematic, because the network game takes that for its own.
                body.constraints = IsOut ? RigidbodyConstraints.FreezeAll : RigidbodyConstraints.None;
                foreach (var part in colliders) part.enabled = !IsOut;
                if (IsOut) ComeToRest();
            }
        }

        /// <summary>Whether it was thrown out of a Knockout.</summary>
        public bool IsOut => secondsOut != null;

        /// <summary>How many tomatoes have hit the Driver. Only ever grows, and is decided by the Host. It is no Bump.</summary>
        public int TomatoesTaken { get; private set; }

        /// <summary>What whoever drives it wanted in the last step. Also known of a Player who is out.</summary>
        public VehicleInput Input { get; private set; }

        /// <summary>The steering input of the last step.</summary>
        public float Steer { get; private set; }

        public bool IsGrounded { get; private set; }

        /// <summary>Whether any wheel is in a Puddle, a River or the Sea.</summary>
        public bool IsInWater { get; private set; }

        /// <summary>Whether at least half of the wheels are on the land beside the road.</summary>
        public bool IsBesideRoad { get; private set; }

        /// <summary>Lies on its side or roof.</summary>
        public bool IsOverturned => Vector3.Angle(body.rotation * Vector3.up, Vector3.up) > OverturnedAngle;

        /// <summary>Whether the last input was meant to move it, forwards or backwards.</summary>
        public bool WantsToDrive { get; private set; }

        /// <summary>Whether the last input was meant to move it forwards.</summary>
        public bool WantsToAccelerate { get; private set; }

        /// <summary>The brakes are on, whatever the Player does.</summary>
        public bool IsHeld { get; set; }

        /// <summary>Rolls to a stop, whatever the Player does, because the Driver is out after a Crash.</summary>
        public bool IsDriverless => ejection.State.IsDriverOut;

        /// <summary>Is faster than usual for the moment.</summary>
        public bool IsBoosted { get; set; }

        /// <summary>Is in Limp Mode.</summary>
        public bool IsLimping { get; set; }

        /// <summary>How an oil slick steers the Vehicle, first to one side and then to the other.</summary>
        float Swerve => Mathf.Sin((PowerUpRules.SecondsOfSlipping - powerUps.State.SecondsLeftOfSlipping) * SwervesPerSecond * 2f * Mathf.PI);

        /// <summary>How a Driver among bees steers the Vehicle, besides what they want to.</summary>
        float Buzz
        {
            get
            {
                var turns = (PowerUpRules.SecondsOfBees - powerUps.State.SecondsLeftOfBees) * 2f * Mathf.PI;
                return QuickBuzz * Mathf.Sin(turns * QuickBuzzesPerSecond) + SlowBuzz * Mathf.Sin(turns * SlowBuzzesPerSecond);
            }
        }

        /// <summary>Where a wheel touches the ground, or hangs while in the air, in local space. At rest on level ground before the first step.</summary>
        public Vector3 WheelContactPoint(int wheel) => wheelContactPoints[wheel];

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            bumps = GetComponent<BumpCounter>();
            ejection = GetComponent<Ejection>();
            powerUps = GetComponent<PowerUps>();
            colliders = GetComponents<Collider>();
            body.centerOfMass = CentreOfMass;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            wheelContactPoints = new Vector3[wheelMounts.Length];
            // At rest on level ground, for one that is only looked at.
            for (var i = 0; i < wheelMounts.Length; i++) wheelContactPoints[i] = wheelMounts[i].localPosition + Vector3.down * (SuspensionLength - RestCompression);
        }

        /// <summary>Puts it there at rest, together with its Driver.</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = velocityBeforeStep = Vector3.zero;
            body.angularVelocity = turningBeforeStep = Vector3.zero;
            ejection.CutShort();
            powerUps.CalmDown();
            TakeOnSize();
        }

        /// <summary>Nothing goes on that has just had an effect on it.</summary>
        void ComeToRest()
        {
            body.linearVelocity = velocityBeforeStep = Vector3.zero;
            body.angularVelocity = turningBeforeStep = Vector3.zero;
            ejection.CutShort();
            powerUps.LoseAll();
            TakeOnSize();
            IsGrounded = IsInWater = IsBesideRoad = WantsToDrive = WantsToAccelerate = false;
            Steer = 0f;
        }

        internal void TakeTomato() => TomatoesTaken++;

        /// <summary>Takes over how many the Host has counted.</summary>
        public void AcceptTomatoes(int tomatoesTaken) => TomatoesTaken = tomatoesTaken;

        /// <param name="metres">From middle to middle.</param>
        internal bool IsWithin(float metres, Vehicle other) => Vector3.Distance(body.position, other.body.position) <= metres;

        /// <summary>Each takes over the place, the direction and the speed of the other. Everything else stays as it is.</summary>
        internal void SwapPlacesWith(Vehicle other)
        {
            var (own, its) = (PoseAtPlaceOf(other), other.PoseAtPlaceOf(this));
            var (velocity, turning) = (body.linearVelocity, body.angularVelocity);
            MoveOnFrom(own, other.body.linearVelocity, other.body.angularVelocity);
            other.MoveOnFrom(its, velocity, turning);
        }

        void MoveOnFrom(Pose pose, Vector3 velocity, Vector3 turning)
        {
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            body.position = pose.position;
            body.rotation = pose.rotation;
            body.linearVelocity = velocityBeforeStep = velocity;
            body.angularVelocity = turningBeforeStep = turning;
        }

        /// <summary>The middle of a giant car is higher above the ground.</summary>
        Pose PoseAtPlaceOf(Vehicle other) =>
            new Pose(other.body.position + other.body.rotation * Vector3.up * (Contest.RideHeight * (Size - other.Size)), other.body.rotation);

        /// <summary>Whether nothing would be in its way at the place of another one after they have swapped. A giant car needs more room than others.</summary>
        internal bool HasRoomAtPlaceOf(Vehicle other)
        {
            var (own, its) = (PoseAtPlaceOf(other), other.PoseAtPlaceOf(this));
            if (other.colliders.Any(part => ReachesInto(own, part, its))) return false;
            var count = Physics.OverlapSphereNonAlloc(own.position, Radius * Size, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (Found[i].attachedRigidbody is { } thing && (thing == body || thing == other.body)) continue;
                if (ReachesInto(own, Found[i], new Pose(Found[i].transform.position, Found[i].transform.rotation))) return false;
            }
            return true;
        }

        /// <param name="own">Where the Vehicle would be.</param>
        /// <param name="its">Where the other thing would be.</param>
        bool ReachesInto(Pose own, Collider thing, Pose its)
        {
            foreach (var part in colliders)
                if (Physics.ComputePenetration(part, own.position, own.rotation, thing, its.position, its.rotation, out _, out var depth) && depth > DeepestTouch) return true;
            return false;
        }

        /// <summary>A boxing glove throws it off its line.</summary>
        /// <param name="sideways">The way it is pushed.</param>
        /// <param name="cause">The one that used the glove.</param>
        public void TakePunch(Vector3 sideways, Vehicle cause)
        {
            var push = (sideways * PunchSideways + Vector3.up * PunchUpwards) * Mathf.Sqrt(ReferenceWeight / Weight);
            body.AddForce(push - Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up) * ShareOfSpeedLostToPunch, ForceMode.VelocityChange);
            bumps.TakePunch(cause);
        }

        /// <summary>A scare horn makes it jump aside. That is no Bump.</summary>
        /// <param name="away">From the one that used it.</param>
        public void TakeFright(Vector3 away) =>
            body.AddForce((away * FrightSideways + Vector3.up * FrightUpwards) * Mathf.Sqrt(ReferenceWeight / Weight), ForceMode.VelocityChange);

        void TakeOnSize()
        {
            if (transform.localScale.x != Size) transform.localScale = Vector3.one * Size;
            // On its own, because the network game corrects only the size.
            if (body.centerOfMass != CentreOfMass * Size) body.centerOfMass = CentreOfMass * Size;
        }

        /// <summary>Applies one step of driving. Call it once before each physics step.</summary>
        public void Step(VehicleInput input, float deltaTime)
        {
            Input = input;
            if (IsOut) return;
            bumps.Step(deltaTime);
            ejection.Step(deltaTime);
            powerUps.Step(input.UsePowerUp, canUse: !IsDriverless && !IsHeld, deltaTime);
            if (IsDriverless) input = default;
            if (powerUps.State.IsScared) input.Throttle = Mathf.Min(0f, input.Throttle);
            if (powerUps.State.HasBees) input.Steer += Buzz;
            velocityBeforeStep = body.linearVelocity;
            turningBeforeStep = body.angularVelocity;
            Steer = Mathf.Clamp(powerUps.State.IsSlipping ? input.Steer * SlippingSteerFactor + Swerve : input.Steer, -1f, 1f);
            WantsToDrive = !input.Handbrake && Mathf.Abs(input.Throttle) >= LeastThrottleToDrive;
            WantsToAccelerate = WantsToDrive && input.Throttle > 0f;
            if (IsHeld) input.Handbrake = true;
            TakeOnSize();
            // So heavy that others bounce off.
            body.mass = Weight * (powerUps.State.IsShielded ? ShieldedWeightFactor : 1f);

            var groundNormal = ApplySuspension(out var groundedShare, out var roughShare, out var wetShare, out var groundGrip);
            IsGrounded = groundedShare > 0f;
            IsInWater = wetShare > 0f;
            IsBesideRoad = roughShare >= 0.5f;
            LevelOut(1f - groundedShare, deltaTime);
            if (!IsGrounded) return;

            var topSpeed = TopSpeedOnRoad * Mathf.Lerp(1f, Stats.roughGround, roughShare) * Mathf.Lerp(1f, PuddleSpeedFactor, wetShare);
            var grip = Stats.grip * groundGrip * Mathf.Lerp(1f, PuddleGripFactor, wetShare) * (powerUps.State.IsSlipping ? SlippingGripFactor : 1f);
            ApplySlowingGround(topSpeed, groundNormal, Mathf.Max(roughShare, wetShare), deltaTime);
            if (input.Handbrake) ApplyHandbrake(groundNormal, groundedShare, deltaTime);
            else ApplyDrive(Mathf.Clamp(input.Throttle, -1f, 1f), topSpeed, groundNormal, groundedShare, deltaTime);
            ApplyGrip(grip, groundNormal, input.Handbrake, groundedShare, deltaTime);
            ApplySteering(grip, input.Handbrake, groundedShare, deltaTime);
        }

        /// <summary>Whether a wheel is on the ground right now.</summary>
        public bool CanPushOffGround
        {
            get
            {
                for (var i = 0; i < wheelMounts.Length; i++)
                    if (ReachesGround(i, out _)) return true;
                return false;
            }
        }

        Vector3 MountInWorld(int wheel) => body.position + body.rotation * wheelMounts[wheel].localPosition * Size;

        bool ReachesGround(int wheel, out RaycastHit hit) => Physics.Raycast(MountInWorld(wheel), body.rotation * Vector3.down, out hit,
            SuspensionLength * Size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        /// <param name="groundedShare">0 with all wheels in the air, 1 with all of them on the ground.</param>
        /// <param name="roughShare">0 with no wheel on rough ground, 1 with all of them on it.</param>
        /// <param name="wetShare">0 with no wheel on wet ground, 1 with all of them in one.</param>
        /// <param name="groundGrip">Share of the grip that the ground leaves.</param>
        Vector3 ApplySuspension(out float groundedShare, out float roughShare, out float wetShare, out float groundGrip)
        {
            var weightPerWheel = body.mass * Physics.gravity.magnitude / wheelMounts.Length;
            var normalSum = Vector3.zero;
            var touching = 0;
            var onRoughGround = 0;
            var onWetGround = 0;
            var isSlippery = false;
            groundGrip = 1f;
            for (var i = 0; i < wheelMounts.Length; i++)
            {
                var mount = wheelMounts[i].localPosition;
                var length = SuspensionLength;
                if (ReachesGround(i, out var hit))
                {
                    length = hit.distance / Size;
                    var spring = weightPerWheel * (SuspensionLength - length) / RestCompression;
                    var damper = body.mass / wheelMounts.Length * SuspensionDamping * Vector3.Dot(body.GetPointVelocity(hit.point), hit.normal);
                    body.AddForceAtPosition(hit.normal * Mathf.Max(0f, spring - damper), MountInWorld(i));
                    normalSum += hit.normal;
                    touching++;
                    isSlippery |= OilSlick.IsAt(hit.point) || Tomato.IsAt(hit.point);
                    if (hit.collider.TryGetComponent<TrackSurface>(out var ground))
                    {
                        groundGrip = ground.Grip;
                        if (ground.IsRoughAt(hit.point)) onRoughGround++;
                        if (ground.IsWetAt(hit.point)) onWetGround++;
                    }
                }
                wheelContactPoints[i] = mount + Vector3.down * length;
            }
            if (isSlippery) powerUps.Slip();
            groundedShare = touching / (float)wheelMounts.Length;
            roughShare = onRoughGround / (float)wheelMounts.Length;
            wetShare = onWetGround / (float)wheelMounts.Length;
            return normalSum.normalized;
        }

        /// <summary>Slows down whatever is too fast for the ground, also when gliding or drifting across it.</summary>
        void ApplySlowingGround(float topSpeed, Vector3 groundNormal, float share, float deltaTime)
        {
            var velocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
            var excess = Mathf.Max(0f, velocity.magnitude - topSpeed);
            body.AddForce(-velocity.normalized * Mathf.Min(excess, SlowingGroundDeceleration * share * deltaTime), ForceMode.VelocityChange);
        }

        /// <param name="topSpeed">On the ground it is driving on.</param>
        void ApplyDrive(float throttle, float topSpeed, Vector3 groundNormal, float groundedShare, float deltaTime)
        {
            var forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, groundNormal).normalized;
            var speed = Vector3.Dot(body.linearVelocity, forward);

            var targetSpeed = throttle * TopSpeedOnRoad * (throttle < 0f ? ReverseSpeedFactor : 1f);
            var braking = throttle * speed < 0f;
            var rate = Mathf.Max(CoastingDeceleration, Acceleration * Mathf.Abs(throttle) * (braking ? BrakingFactor : 1f));
            var change = Mathf.MoveTowards(speed, targetSpeed, rate * groundedShare * deltaTime) - speed;

            // Sideways speed counts too, otherwise drifting would be faster than driving straight.
            var gainingSpeed = change * speed > 0f;
            // The magnet may make it faster than it can drive.
            if (powerUps.PulledTo && throttle > 0f) change = Mathf.Max(0f, change);
            if (gainingSpeed) change = Mathf.Clamp(change, -SpeedReserve(topSpeed, groundNormal), SpeedReserve(topSpeed, groundNormal));
            body.AddForce(forward * change, ForceMode.VelocityChange);
        }

        void ApplyHandbrake(Vector3 groundNormal, float groundedShare, float deltaTime)
        {
            var forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, groundNormal).normalized;
            var speed = Vector3.Dot(body.linearVelocity, forward);
            var change = Mathf.MoveTowards(speed, 0f, HandbrakeDeceleration * groundedShare * deltaTime) - speed;
            body.AddForce(forward * change, ForceMode.VelocityChange);
        }

        float SpeedReserve(float topSpeed, Vector3 groundNormal) =>
            Mathf.Max(0f, topSpeed - Vector3.ProjectOnPlane(body.linearVelocity, groundNormal).magnitude);

        /// <summary>Cancels sideways movement, but only as fast as the tyres can. The rest is drift.</summary>
        void ApplyGrip(float grip, Vector3 groundNormal, bool handbrake, float groundedShare, float deltaTime)
        {
            var right = Vector3.ProjectOnPlane(body.rotation * Vector3.right, groundNormal).normalized;
            var sideSpeed = Vector3.Dot(body.linearVelocity, right);
            if (handbrake) grip *= HandbrakeGripFactor;
            var change = Mathf.MoveTowards(sideSpeed, 0f, grip * groundedShare * deltaTime) - sideSpeed;
            body.AddForce(right * change, ForceMode.VelocityChange);
        }

        /// <summary>
        /// Turns as tightly as the grip allows at this speed, plus a little more, so that the tail
        /// steps out in fast corners. The extra shrinks as the drift grows, so it never spins out.
        /// </summary>
        void ApplySteering(float grip, bool handbrake, float groundedShare, float deltaTime)
        {
            var speed = ForwardSpeed;
            var pace = Mathf.Abs(speed);
            var tightest = pace / (handbrake ? HandbrakeTurnRadius : TightestTurnRadius);
            var driftLimit = Mathf.Min(WidestDriftAngle, DriftAngleTimesGrip / Stats.grip) + (handbrake ? HandbrakeDriftAngle : 0f);
            var oversteer = (handbrake ? HandbrakeOversteerRate : OversteerRate) * (1f - OutwardDriftAngle(speed) / driftLimit);
            var holdable = Mathf.Max(0f, grip / Mathf.Max(pace, 0.1f) + oversteer);
            var targetRate = Steer * Mathf.Sign(speed) * Mathf.Min(tightest, holdable);

            var up = body.rotation * Vector3.up;
            var rate = Vector3.Dot(body.angularVelocity, up);
            // Softened, so that a heavy one can still get around the others.
            var agility = TurnInRate * Stats.agility * Mathf.Sqrt(ReferenceWeight / Stats.weight);
            var change = Mathf.MoveTowards(rate, targetRate, agility * groundedShare * deltaTime) - rate;
            body.AddTorque(up * change, ForceMode.VelocityChange);
        }

        /// <summary>Turns the wheels back towards the ground when they have lost it, for forgiving landings.</summary>
        void LevelOut(float strength, float deltaTime)
        {
            var up = body.rotation * Vector3.up;
            var towardsUpright = Vector3.Cross(up, Vector3.up);
            body.AddTorque((towardsUpright * LevellingStrength - body.angularVelocity * LevellingDamping) * (strength * deltaTime), ForceMode.VelocityChange);
        }

        /// <summary>Degrees by which the Vehicle slides towards the outside of the corner it is steered into.</summary>
        float OutwardDriftAngle(float speed)
        {
            var sideSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.right);
            return Mathf.Atan2(-sideSpeed * Mathf.Sign(Steer), Mathf.Abs(speed) + 1f) * Mathf.Rad2Deg;
        }
    }
}
