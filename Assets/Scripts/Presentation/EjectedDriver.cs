using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the Driver on the way out of the Vehicle and back after a Crash. All PCs show
    /// the Driver getting up at the same place. How exactly they fly there and jump aside is up to each PC.
    /// </summary>
    // After the swearing, which moves the same arm.
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Vehicle), typeof(Ejection))]
    public sealed class EjectedDriver : MonoBehaviour
    {
        // m from the ground to the origin of the Driver.
        const float StandingHeight = 0.75f;
        const float LyingHeight = 0.45f;

        const float ClimbHeight = 1.1f;
        const float ShareOfGettingUp = 0.4f;
        const float ShakesOfHead = 2.5f;
        const float ShakeAngle = 40f;
        const float StepsPerSecond = 3.5f;
        const float LegAngle = 50f;
        const float LegAngleSitting = 75f;
        const float ArmAngleThrownUp = 150f;
        const float WaveAngle = 25f;
        const float WavesPerSecond = 1.1f;
        // A little shorter than when it is raised to swear, so that the hands stay off the ground.
        const float ArmSize = 0.8f;
        // m. Keeps the limbs off the ground while the body turns upright.
        const float HopToGetUp = 0.2f;

        // From one Crash to the next. A corrected prediction differs less.
        const float SecondsBetweenCrashes = 0.5f;

        const float SecondsToJumpAside = 0.5f;
        const float MetresToJumpAside = 1.3f;
        const float HeightToJumpAside = 0.9f;
        const float MetresToNotice = 4f;
        const float SlowestToFear = 3f;

        static readonly Collider[] Found = new Collider[32];

        [SerializeField] Transform driver;
        [SerializeField, Tooltip("Turns at the neck")] Transform head;
        [SerializeField, Tooltip("Turns at the shoulder")] Transform leftArm;
        [SerializeField, Tooltip("Turns at the shoulder. Only shown outside of the Vehicle")] Transform rightArm;
        [SerializeField, Tooltip("Turn at the hip. Only shown outside of the Vehicle")] Transform[] legs;

        Vehicle vehicle;
        Ejection ejection;
        EjectorSeat seat;
        Transform[] limbs;
        Rigidbody ownBody;
        LimpBody limp;
        bool isShownOut;
        Vector3 aside;
        float secondsSinceJump;

        /// <summary>Wherever they are, also if they sit in the Vehicle.</summary>
        public Vector3 Place => driver.position;

        public bool IsShakingHead =>
            ejection.State.Phase == EjectionPhase.GettingUp && ejection.State.SecondsInPhase >= ShareOfGettingUp * EjectionRules.SecondsToGetUp;

        /// <summary>Whether they are out and have hit the ground.</summary>
        public bool HasLanded => ejection.State.IsDriverOut && (limp?.HasLanded ?? ejection.State.Phase != EjectionPhase.Flying);

        void Awake()
        {
            // In the order of the limp body.
            limbs = new[] { head, leftArm, rightArm, legs[0], legs[1] };
            ownBody = GetComponent<Rigidbody>();
            vehicle = GetComponent<Vehicle>();
            ejection = GetComponent<Ejection>();
            seat = GetComponent<EjectorSeat>();
            ShowLimbs(false);
        }

        void LateUpdate()
        {
            var isOut = ejection.State.IsDriverOut;
            if (isOut && !isShownOut) secondsSinceJump = SecondsToJumpAside;
            isShownOut = isOut;
            // In the ejector seat they are to be seen as well.
            ShowLimbs(isOut || vehicle.IsOut);
            if (isOut) Show(ejection.State);
            else SitDown();
        }

        void SitDown()
        {
            limp = null;
            driver.SetLocalPositionAndRotation(vehicle.Model.DriverPlace, Quaternion.identity);
            head.localRotation = Quaternion.identity;
            if (!vehicle.IsOut) return;
            if (seat.IsInBalloon) Wave();
            else ThrowUpArms();
        }

        /// <summary>In the basket of the Balloon, with the other hand on its rim.</summary>
        void Wave()
        {
            foreach (var leg in legs) leg.localRotation = Quaternion.identity;
            leftArm.localScale = rightArm.localScale = Vector3.one * ArmSize;
            leftArm.localRotation = Quaternion.Euler(-WaveAngle, 0f, -WaveAngle);
            rightArm.localRotation = Quaternion.Euler(0f, 0f, ArmAngleThrownUp + WaveAngle * Mathf.Sin(Time.time * WavesPerSecond * 2f * Mathf.PI));
        }

        /// <summary>In the ejector seat.</summary>
        void ThrowUpArms()
        {
            foreach (var leg in legs) leg.localRotation = Quaternion.Euler(-LegAngleSitting, 0f, 0f);
            leftArm.localScale = rightArm.localScale = Vector3.one * ArmSize;
            leftArm.localRotation = Quaternion.Euler(0f, 0f, -ArmAngleThrownUp);
            rightArm.localRotation = Quaternion.Euler(0f, 0f, ArmAngleThrownUp);
        }

        void Show(EjectionState state)
        {
            var inVehicle = driver.parent.TransformPoint(vehicle.Model.DriverPlace);
            var place = ejection.DriverPlace;
            var heading = Quaternion.Euler(0f, ejection.DriverFacing, 0f);
            head.localRotation = Quaternion.identity;
            leftArm.localScale = rightArm.localScale = Vector3.one * ArmSize;
            var isRunning = state.Phase == EjectionPhase.RunningBack;
            Swing(isRunning ? Mathf.Sin(state.SecondsInPhase * StepsPerSecond * 2f * Mathf.PI) : 0f);
            switch (state.Phase)
            {
                case EjectionPhase.Flying:
                    Fly(inVehicle, place, state);
                    break;
                case EjectionPhase.GettingUp:
                    // It is still in the air if somebody has just driven into it.
                    MoveLimpBody(place, EjectionRules.SecondsOfFlying + state.SecondsInPhase);
                    GetUp(place, heading, state.SecondsInPhase / EjectionRules.SecondsToGetUp);
                    break;
                case EjectionPhase.RunningBack:
                    StandAt(place, heading);
                    break;
                case EjectionPhase.ClimbingIn:
                    var share = Mathf.Clamp01(state.SecondsInPhase / EjectionRules.SecondsToClimbIn);
                    driver.SetPositionAndRotation(Arc(place + Vector3.up * StandingHeight, inVehicle, ClimbHeight, share), Quaternion.Slerp(heading, driver.parent.rotation, share));
                    break;
            }
        }

        void Fly(Vector3 inVehicle, Vector3 place, EjectionState state)
        {
            if (limp == null || limp.Seconds > state.SecondsSinceCrash + SecondsBetweenCrashes)
                limp = new LimpBody(ownBody, inVehicle, driver.parent.rotation, driver.lossyScale.x, place, state.Jolt);
            MoveLimpBody(place, state.SecondsInPhase);
            driver.SetPositionAndRotation(limp.Position, limp.Rotation);
            for (var i = 0; i < limbs.Length; i++) limbs[i].localRotation = limp.RotationOf(i);
        }

        void MoveLimpBody(Vector3 place, float seconds) => limp?.MoveUntil(seconds, place, driver.lossyScale.x);

        void GetUp(Vector3 place, Quaternion heading, float share)
        {
            var upright = Mathf.SmoothStep(0f, 1f, share / ShareOfGettingUp);
            var shaking = Mathf.Clamp01((share - ShareOfGettingUp) / (1f - ShareOfGettingUp));
            head.localRotation = Quaternion.Euler(0f, Mathf.Sin(shaking * ShakesOfHead * 2f * Mathf.PI) * ShakeAngle, 0f);
            StandAt(place, heading);
            // Somebody who has just joined the game has not seen the flight.
            var from = limp?.Position ?? place + Vector3.up * LyingHeight;
            var rotation = limp?.Rotation ?? heading * Quaternion.Euler(90f, 0f, 0f);
            driver.SetPositionAndRotation(Vector3.Lerp(from, driver.position, upright) + Vector3.up * (HopToGetUp * Mathf.Sin(upright * Mathf.PI)),
                Quaternion.Slerp(rotation, driver.rotation, upright));
            if (limp == null) return;
            for (var i = 0; i < limbs.Length; i++) limbs[i].localRotation = Quaternion.Slerp(limp.RotationOf(i), limbs[i].localRotation, upright);
        }

        void StandAt(Vector3 place, Quaternion rotation)
        {
            LookOutForVehicles(place);
            var share = Mathf.Clamp01(secondsSinceJump / SecondsToJumpAside);
            var jump = Mathf.Sin(share * Mathf.PI);
            driver.SetPositionAndRotation(place + Vector3.up * (StandingHeight + jump * HeightToJumpAside) + aside * (jump * MetresToJumpAside), rotation);
        }

        /// <summary>Starts to jump aside when another Vehicle comes along. It could not hurt the Driver.</summary>
        void LookOutForVehicles(Vector3 place)
        {
            secondsSinceJump += Time.deltaTime;
            if (secondsSinceJump < SecondsToJumpAside) return;
            var count = Physics.OverlapSphereNonAlloc(place, MetresToNotice, Found);
            for (var i = 0; i < count; i++)
            {
                var body = Found[i].attachedRigidbody;
                if (!body || body.gameObject == gameObject || !body.TryGetComponent<Vehicle>(out _)) continue;
                var way = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
                var towardsDriver = Vector3.ProjectOnPlane(place - body.position, Vector3.up);
                if (way.magnitude < SlowestToFear || Vector3.Dot(way, towardsDriver) < 0f) continue;

                var sideways = Vector3.Cross(Vector3.up, way.normalized);
                aside = Vector3.Dot(sideways, towardsDriver) < 0f ? -sideways : sideways;
                secondsSinceJump = 0f;
                return;
            }
        }

        void Swing(float forwards)
        {
            legs[0].localRotation = Quaternion.Euler(forwards * LegAngle, 0f, 0f);
            legs[1].localRotation = Quaternion.Euler(-forwards * LegAngle, 0f, 0f);
            leftArm.localRotation = Quaternion.Euler(-forwards * LegAngle, 0f, -15f);
            rightArm.localRotation = Quaternion.Euler(forwards * LegAngle, 0f, 15f);
        }

        void ShowLimbs(bool isOut)
        {
            rightArm.gameObject.SetActive(isOut);
            foreach (var leg in legs) leg.gameObject.SetActive(isOut);
        }

        static Vector3 Arc(Vector3 from, Vector3 to, float height, float share) =>
            Vector3.Lerp(from, to, share) + Vector3.up * (height * 4f * share * (1f - share));
    }
}
