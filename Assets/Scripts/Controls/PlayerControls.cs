using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Turns a Player's gamepad or keyboard into the input of their Vehicle.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerControls : MonoBehaviour
    {
        const float StickDeadZone = 0.2f;
        const float TriggerDeadZone = 0.1f;
        const float FullSteerAngle = 30f;
        const float BehindAngle = 170f;
        const float BackUpBelowSpeed = 2f;
        const float BackUpFromAngle = 45f;
        const float TouchingDistance = 2f;
        const float RoomToTurn = 5f;

        [SerializeField] InputActionAsset actions;
        [SerializeField] SteeringMode steeringMode;

        Vehicle vehicle;
        InputActionAsset ownActions;
        InputAction steer;
        InputAction throttle;
        InputAction direction;
        InputAction reverse;
        InputAction switchSteeringMode;

        public SteeringMode SteeringMode => steeringMode;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            ownActions = Instantiate(actions);
            var driving = ownActions.FindActionMap("Driving", throwIfNotFound: true);
            steer = driving.FindAction("Steer", throwIfNotFound: true);
            throttle = driving.FindAction("Throttle", throwIfNotFound: true);
            direction = driving.FindAction("Direction", throwIfNotFound: true);
            reverse = driving.FindAction("Reverse", throwIfNotFound: true);
            switchSteeringMode = driving.FindAction("Switch Steering Mode", throwIfNotFound: true);
            switchSteeringMode.performed += _ => SwitchSteeringMode();
        }

        void OnEnable() => ownActions.Enable();

        void OnDisable() => ownActions.Disable();

        void OnDestroy() => Destroy(ownActions);

        void FixedUpdate() => vehicle.Step(ReadInput(), Time.fixedDeltaTime);

        VehicleInput ReadInput() =>
            steeringMode == SteeringMode.ScreenRelative ? ReadScreenRelative() : ReadVehicleRelative();

        void SwitchSteeringMode() => steeringMode = steeringMode == SteeringMode.VehicleRelative
            ? SteeringMode.ScreenRelative
            : SteeringMode.VehicleRelative;

        VehicleInput ReadVehicleRelative() => new VehicleInput
        {
            Steer = steer.ReadValue<float>(),
            Throttle = UnlessReversing(throttle.ReadValue<float>())
        };

        VehicleInput ReadScreenRelative()
        {
            var input = new VehicleInput();
            var stick = direction.ReadValue<Vector2>();
            if (stick.magnitude > StickDeadZone)
            {
                var heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                var angle = Vector3.SignedAngle(heading, ToWorld(stick), Vector3.up);

                // Straight behind, both sides are equally near. Settle for one instead of wavering.
                if (angle < -BehindAngle) angle = BehindAngle;
                input.Steer = Mathf.Clamp(angle / FullSteerAngle, -1f, 1f);
                input.Throttle = Mathf.Min(1f, stick.magnitude) * (ShouldBackUp(Mathf.Abs(angle)) ? -1f : 1f);
            }

            input.Throttle = UnlessReversing(input.Throttle);

            // Backwards, the wheels must point the other way for the nose to swing to the wanted side.
            if (vehicle.ForwardSpeed < 0f) input.Steer = -input.Steer;
            return input;
        }

        /// <summary>
        /// Backs up when the Player points away from something the Vehicle is standing in front of.
        /// Pushing against it would keep the Vehicle from turning.
        /// </summary>
        bool ShouldBackUp(float angle)
        {
            if (angle < BackUpFromAngle || vehicle.ForwardSpeed > BackUpBelowSpeed) return false;

            var alreadyBackingUp = vehicle.ForwardSpeed < -0.5f;
            var distance = alreadyBackingUp ? RoomToTurn : TouchingDistance;
            return Physics.SphereCast(transform.position, 0.5f, transform.forward, out _, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        float UnlessReversing(float forwardThrottle)
        {
            var reversing = reverse.ReadValue<float>();
            return reversing > TriggerDeadZone ? -reversing : forwardThrottle;
        }

        static Vector3 ToWorld(Vector2 onScreen)
        {
            var view = Camera.main.transform;
            var up = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            return view.right * onScreen.x + up * onScreen.y;
        }
    }
}
