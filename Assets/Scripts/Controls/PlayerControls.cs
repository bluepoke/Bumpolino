using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Lets a single Player drive a Vehicle outside of a network game.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerControls : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        Vehicle vehicle;
        PlayerDevices devices;

        void Awake() => vehicle = GetComponent<Vehicle>();

        void OnEnable() => devices = new PlayerDevices(actions);

        void OnDisable() => devices.Dispose();

        void FixedUpdate() => vehicle.Step(devices.ReadInput(), Time.fixedDeltaTime);
    }
}
