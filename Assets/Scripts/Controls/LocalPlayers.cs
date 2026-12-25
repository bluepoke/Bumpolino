using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>The Players on this PC. Each of them joins the Race by pressing a button on their device.</summary>
    public sealed class LocalPlayers : MonoBehaviour
    {
        public const int MostPlayers = 4;

        [SerializeField] Race race;
        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField] InputActionAsset actions;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        readonly Dictionary<DeviceShare, PlayerDevices> taken = new Dictionary<DeviceShare, PlayerDevices>();

        /// <summary>In the order in which their Players have joined.</summary>
        public IReadOnlyList<Vehicle> Vehicles => vehicles;

        public bool CanJoin => vehicles.Count < MostPlayers && race.IsOpen;

        void Update()
        {
            foreach (var share in DeviceShare.Connected())
            {
                if (!CanJoin || taken.ContainsKey(share) || !share.AsksToJoin()) continue;
                taken[share] = new PlayerDevices(actions, share);
                Join(taken[share]);
            }
        }

        void OnDestroy()
        {
            foreach (var devices in taken.Values) devices.Dispose();
        }

        public Vehicle Join(IVehicleControls controls)
        {
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.GetComponent<PlayerControls>().DriveWith(controls);
            race.Enter(vehicle);
            vehicles.Add(vehicle);
            return vehicle;
        }
    }
}
