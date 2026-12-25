using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>The Players on this PC. Each of them joins the Race by pressing a button on their device and then chooses a Vehicle by steering.</summary>
    public sealed class LocalPlayers : MonoBehaviour
    {
        public const int MostPlayers = 4;

        const float SteerToChoose = 0.6f;
        const float SteerToChooseAgain = 0.3f;

        [SerializeField] Race race;
        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField] VehicleModels models;
        [SerializeField] InputActionAsset actions;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        readonly List<IVehicleControls> controls = new List<IVehicleControls>();
        readonly List<bool> isSteering = new List<bool>();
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
            for (var i = 0; i < vehicles.Count; i++) LetChoose(i);
        }

        /// <summary>Leafs through the Vehicle Models, one for each time that the Player steers.</summary>
        void LetChoose(int player)
        {
            var steer = controls[player].ReadInput().Steer;
            var wasSteering = isSteering[player];
            isSteering[player] = Mathf.Abs(steer) > (wasSteering ? SteerToChooseAgain : SteerToChoose);
            if (isSteering[player] && !wasSteering) race.Choose(vehicles[player], models.After(vehicles[player].Model, steer > 0f ? 1 : -1));
        }

        void OnDestroy()
        {
            foreach (var devices in taken.Values) devices.Dispose();
        }

        public Vehicle Join(IVehicleControls newControls)
        {
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.GetComponent<PlayerControls>().DriveWith(newControls);
            race.Enter(vehicle);
            vehicles.Add(vehicle);
            controls.Add(newControls);
            // Whoever joins while steering does not mean to choose.
            isSteering.Add(true);
            return vehicle;
        }
    }
}
