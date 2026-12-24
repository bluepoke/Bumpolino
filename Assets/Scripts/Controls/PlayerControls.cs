using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Lets a Player drive a Vehicle outside of a network game, with every device unless told otherwise.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerControls : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        Vehicle vehicle;
        IVehicleControls given;
        PlayerDevices allDevices;

        void Awake() => vehicle = GetComponent<Vehicle>();

        void OnEnable()
        {
            if (given == null) allDevices = new PlayerDevices(actions);
        }

        void OnDisable() => ReleaseAllDevices();

        /// <param name="controls">Still belong to the caller.</param>
        public void DriveWith(IVehicleControls controls)
        {
            given = controls;
            ReleaseAllDevices();
        }

        void FixedUpdate() => vehicle.Step((given ?? allDevices).ReadInput(), Time.fixedDeltaTime);

        void ReleaseAllDevices()
        {
            allDevices?.Dispose();
            allDevices = null;
        }
    }
}
