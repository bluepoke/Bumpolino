using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Turns a Player's gamepad or keyboard into the input of their Vehicle.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerControls : MonoBehaviour
    {
        const float DeadZone = 0.2f;
        const float FullSteerAngle = 30f;

        [SerializeField] InputActionAsset actions;
        [SerializeField] SteeringMode steeringMode;

        Vehicle vehicle;
        InputActionAsset ownActions;
        InputAction steer;
        InputAction throttle;
        InputAction direction;
        InputAction reverse;
        InputAction switchSteeringMode;

        public SteeringMode SteeringMode { get => steeringMode; set => steeringMode = value; }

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

        public VehicleInput ReadInput() =>
            steeringMode == SteeringMode.ScreenRelative ? ReadScreenRelative() : ReadVehicleRelative();

        void SwitchSteeringMode() => steeringMode = steeringMode == SteeringMode.VehicleRelative
            ? SteeringMode.ScreenRelative
            : SteeringMode.VehicleRelative;

        VehicleInput ReadVehicleRelative()
        {
            var reversing = reverse.ReadValue<float>();
            return new VehicleInput
            {
                Steer = steer.ReadValue<float>(),
                Throttle = reversing > 0f ? -reversing : throttle.ReadValue<float>()
            };
        }

        VehicleInput ReadScreenRelative()
        {
            var input = new VehicleInput();
            var stick = direction.ReadValue<Vector2>();
            if (stick.magnitude > DeadZone)
            {
                var heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                input.Steer = Mathf.Clamp(Vector3.SignedAngle(heading, ToWorld(stick), Vector3.up) / FullSteerAngle, -1f, 1f);
                input.Throttle = Mathf.Min(1f, stick.magnitude);
            }

            var reversing = reverse.ReadValue<float>();
            if (reversing > 0f) input.Throttle = -reversing;

            // Backwards, the wheels must point the other way for the nose to swing to the wanted side.
            if (vehicle.ForwardSpeed < 0f) input.Steer = -input.Steer;
            return input;
        }

        static Vector3 ToWorld(Vector2 onScreen)
        {
            var view = Camera.main.transform;
            var up = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            return view.right * onScreen.x + up * onScreen.y;
        }
    }
}
