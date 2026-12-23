using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Turns a Player's gamepad or keyboard into the input of their Vehicle.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerControls : MonoBehaviour
    {
        const float TriggerDeadZone = 0.1f;

        [SerializeField] InputActionAsset actions;

        Vehicle vehicle;
        InputActionAsset ownActions;
        InputAction steer;
        InputAction throttle;
        InputAction brake;
        InputAction handbrake;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            ownActions = Instantiate(actions);
            var driving = ownActions.FindActionMap("Driving", throwIfNotFound: true);
            steer = driving.FindAction("Steer", throwIfNotFound: true);
            throttle = driving.FindAction("Throttle", throwIfNotFound: true);
            brake = driving.FindAction("Brake", throwIfNotFound: true);
            handbrake = driving.FindAction("Handbrake", throwIfNotFound: true);
        }

        void OnEnable() => ownActions.Enable();

        void OnDisable() => ownActions.Disable();

        void OnDestroy() => Destroy(ownActions);

        void FixedUpdate() => vehicle.Step(ReadInput(), Time.fixedDeltaTime);

        VehicleInput ReadInput()
        {
            var braking = brake.ReadValue<float>();
            return new VehicleInput
            {
                Steer = steer.ReadValue<float>(),
                Throttle = braking > TriggerDeadZone ? -braking : throttle.ReadValue<float>(),
                Handbrake = handbrake.IsPressed()
            };
        }
    }
}
