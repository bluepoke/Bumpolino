using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>Lets a Player or Bot drive a Vehicle outside of a network game. A Player uses every device unless told otherwise.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerControls : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        Vehicle vehicle;
        IVehicleControls givenControls;
        PlayerDevices allDevices;

        void Awake() => vehicle = GetComponent<Vehicle>();

        void OnEnable()
        {
            if (givenControls == null) allDevices = new PlayerDevices(actions);
        }

        void OnDisable() => ReleaseAllDevices();

        /// <param name="controls">Still belong to the caller.</param>
        public void DriveWith(IVehicleControls controls)
        {
            givenControls = controls;
            ReleaseAllDevices();
        }

        void FixedUpdate() => vehicle.Step((givenControls ?? allDevices).ReadInput(), Time.fixedDeltaTime);

        void ReleaseAllDevices()
        {
            allDevices?.Dispose();
            allDevices = null;
        }
    }
}
