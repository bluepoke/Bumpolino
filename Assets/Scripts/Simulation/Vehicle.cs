using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Arcade driving model on four sprung wheels. All state that matters for driving lives in the
    /// Rigidbody, so that a step can be repeated from an earlier state (see ADR 0001).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(BumpCounter))]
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
        const float RoughGroundSpeedFactor = 0.5f;
        const float RoughGroundDeceleration = 15f;
        const float OverturnedAngle = 45f;
        const float LeastThrottleToDrive = 0.25f;
        const float BoostedSpeedFactor = 1.25f;
        const float BoostedAccelerationFactor = 1.6f;
        const float TurnInRate = 12f;
        const float ReferenceWeight = 1000f;
        const float LevellingStrength = 60f;
        const float LevellingDamping = 9f;

        [SerializeField] VehicleStats stats;
        [SerializeField, Tooltip("Suspension mounts: front left, front right, rear left, rear right")]
        Transform[] wheelMounts;

        Rigidbody body;
        BumpCounter bumps;
        Vector3[] wheelContactPoints;
        Vector3 velocityBeforeStep;
        Vector3 turningBeforeStep;

        public VehicleStats Stats { get => stats; set => stats = value; }

        /// <summary>m/s along the direction the Vehicle is facing, negative when reversing.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);

        /// <summary>
        /// How a place on the Vehicle moved before the last physics step, so also before an impact in it. Includes
        /// turning, because a tail that swings around can hit hard too.
        /// </summary>
        public Vector3 VelocityBeforeStep(Vector3 place) =>
            velocityBeforeStep + Vector3.Cross(turningBeforeStep, place - body.worldCenterOfMass);

        /// <summary>The steering input of the last step.</summary>
        public float Steer { get; private set; }

        public bool IsGrounded { get; private set; }

        /// <summary>Lies on its side or roof.</summary>
        public bool IsOverturned => Vector3.Angle(body.rotation * Vector3.up, Vector3.up) > OverturnedAngle;

        /// <summary>Whether the last input was meant to move it, forwards or backwards.</summary>
        public bool WantsToDrive { get; private set; }

        /// <summary>Whether the last input was meant to move it forwards.</summary>
        public bool WantsToAccelerate { get; private set; }

        /// <summary>The brakes are on, whatever the Player does.</summary>
        public bool IsHeld { get; set; }

        /// <summary>Is faster than usual for the moment.</summary>
        public bool IsBoosted { get; set; }

        /// <summary>Where a wheel touches the ground, or hangs while in the air, in local space.</summary>
        public Vector3 WheelContactPoint(int wheel) => wheelContactPoints[wheel];

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            bumps = GetComponent<BumpCounter>();
            body.centerOfMass = new Vector3(0f, -0.3f, 0f);
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            wheelContactPoints = new Vector3[wheelMounts.Length];
        }

        /// <summary>Puts it there at rest.</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = velocityBeforeStep = Vector3.zero;
            body.angularVelocity = turningBeforeStep = Vector3.zero;
        }

        /// <summary>Applies one step of driving. Call it once before each physics step.</summary>
        public void Step(VehicleInput input, float deltaTime)
        {
            bumps.Step(deltaTime);
            velocityBeforeStep = body.linearVelocity;
            turningBeforeStep = body.angularVelocity;
            Steer = Mathf.Clamp(input.Steer, -1f, 1f);
            WantsToDrive = !input.Handbrake && Mathf.Abs(input.Throttle) >= LeastThrottleToDrive;
            WantsToAccelerate = WantsToDrive && input.Throttle > 0f;
            if (IsHeld) input.Handbrake = true;
            body.mass = stats.weight;

            var groundNormal = ApplySuspension(out var groundedShare, out var roughShare);
            IsGrounded = groundedShare > 0f;
            LevelOut(1f - groundedShare, deltaTime);
            if (!IsGrounded) return;

            var boost = IsBoosted ? BoostedSpeedFactor : 1f;
            var topSpeed = stats.topSpeed * boost * Mathf.Lerp(1f, RoughGroundSpeedFactor, roughShare);
            ApplyRoughGround(topSpeed, groundNormal, roughShare, deltaTime);
            if (input.Handbrake) ApplyHandbrake(groundNormal, groundedShare, deltaTime);
            else ApplyDrive(Mathf.Clamp(input.Throttle, -1f, 1f), topSpeed, groundNormal, groundedShare, deltaTime);
            ApplyGrip(groundNormal, input.Handbrake, groundedShare, deltaTime);
            ApplySteering(input.Handbrake, groundedShare, deltaTime);
        }

        /// <param name="groundedShare">0 with all wheels in the air, 1 with all of them on the ground.</param>
        /// <param name="roughShare">0 with no wheel on rough ground, 1 with all of them on it.</param>
        Vector3 ApplySuspension(out float groundedShare, out float roughShare)
        {
            var weightPerWheel = body.mass * Physics.gravity.magnitude / wheelMounts.Length;
            var normalSum = Vector3.zero;
            var touching = 0;
            var onRoughGround = 0;
            for (var i = 0; i < wheelMounts.Length; i++)
            {
                var mount = wheelMounts[i].localPosition;
                var origin = body.position + body.rotation * mount;
                var down = body.rotation * Vector3.down;
                var length = SuspensionLength;
                if (Physics.Raycast(origin, down, out var hit, SuspensionLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    length = hit.distance;
                    var spring = weightPerWheel * (SuspensionLength - length) / RestCompression;
                    var damper = body.mass / wheelMounts.Length * SuspensionDamping * Vector3.Dot(body.GetPointVelocity(hit.point), hit.normal);
                    body.AddForceAtPosition(hit.normal * Mathf.Max(0f, spring - damper), origin);
                    normalSum += hit.normal;
                    touching++;
                    if (hit.collider.TryGetComponent<RoughGround>(out var ground) && ground.IsRoughAt(hit.point)) onRoughGround++;
                }
                wheelContactPoints[i] = mount + Vector3.down * length;
            }
            groundedShare = touching / (float)wheelMounts.Length;
            roughShare = onRoughGround / (float)wheelMounts.Length;
            return normalSum.normalized;
        }

        /// <summary>Slows down whatever is too fast for the ground, also when gliding or drifting across it.</summary>
        void ApplyRoughGround(float topSpeed, Vector3 groundNormal, float roughShare, float deltaTime)
        {
            var velocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
            var excess = Mathf.Max(0f, velocity.magnitude - topSpeed);
            body.AddForce(-velocity.normalized * Mathf.Min(excess, RoughGroundDeceleration * roughShare * deltaTime), ForceMode.VelocityChange);
        }

        /// <param name="topSpeed">On the ground it is driving on.</param>
        void ApplyDrive(float throttle, float topSpeed, Vector3 groundNormal, float groundedShare, float deltaTime)
        {
            var forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, groundNormal).normalized;
            var speed = Vector3.Dot(body.linearVelocity, forward);

            var boosted = IsBoosted && throttle > 0f;
            var targetSpeed = throttle * stats.topSpeed * (throttle < 0f ? ReverseSpeedFactor : boosted ? BoostedSpeedFactor : 1f);
            var braking = throttle * speed < 0f;
            var rate = Mathf.Max(CoastingDeceleration, stats.acceleration * Mathf.Abs(throttle) * (braking ? BrakingFactor : boosted ? BoostedAccelerationFactor : 1f));
            var change = Mathf.MoveTowards(speed, targetSpeed, rate * groundedShare * deltaTime) - speed;

            // Sideways speed counts too, otherwise drifting would be faster than driving straight.
            var gainingSpeed = change * speed > 0f;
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
        void ApplyGrip(Vector3 groundNormal, bool handbrake, float groundedShare, float deltaTime)
        {
            var right = Vector3.ProjectOnPlane(body.rotation * Vector3.right, groundNormal).normalized;
            var sideSpeed = Vector3.Dot(body.linearVelocity, right);
            var grip = stats.grip * (handbrake ? HandbrakeGripFactor : 1f);
            var change = Mathf.MoveTowards(sideSpeed, 0f, grip * groundedShare * deltaTime) - sideSpeed;
            body.AddForce(right * change, ForceMode.VelocityChange);
        }

        /// <summary>
        /// Turns as tightly as the grip allows at this speed, plus a little more, so that the tail
        /// steps out in fast corners. The extra shrinks as the drift grows, so it never spins out.
        /// </summary>
        void ApplySteering(bool handbrake, float groundedShare, float deltaTime)
        {
            var speed = ForwardSpeed;
            var pace = Mathf.Abs(speed);
            var tightest = pace / (handbrake ? HandbrakeTurnRadius : TightestTurnRadius);
            var driftLimit = Mathf.Min(WidestDriftAngle, DriftAngleTimesGrip / stats.grip) + (handbrake ? HandbrakeDriftAngle : 0f);
            var oversteer = (handbrake ? HandbrakeOversteerRate : OversteerRate) * (1f - OutwardDriftAngle(speed) / driftLimit);
            var holdable = Mathf.Max(0f, stats.grip / Mathf.Max(pace, 0.1f) + oversteer);
            var targetRate = Steer * Mathf.Sign(speed) * Mathf.Min(tightest, holdable);

            var up = body.rotation * Vector3.up;
            var rate = Vector3.Dot(body.angularVelocity, up);
            var agility = TurnInRate * ReferenceWeight / stats.weight;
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
