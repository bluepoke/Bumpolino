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
        readonly List<Choice> choices = new List<Choice>();
        readonly Dictionary<DeviceShare, PlayerDevices> taken = new Dictionary<DeviceShare, PlayerDevices>();

        /// <summary>In the order in which their Players have joined.</summary>
        public IReadOnlyList<Vehicle> Vehicles => vehicles;

        public bool CanJoin => vehicles.Count < MostPlayers && race.IsOpen;

        void Update()
        {
            // Before anybody joins, because their devices tell nothing in the first frame.
            foreach (var choice in choices) Continue(choice);
            foreach (var share in DeviceShare.Connected())
            {
                if (!CanJoin || taken.ContainsKey(share) || !share.AsksToJoin()) continue;
                taken[share] = new PlayerDevices(actions, share);
                Join(taken[share]);
            }
        }

        /// <summary>Leafs through the Vehicle Models, one for each time that the Player steers.</summary>
        void Continue(Choice choice)
        {
            var steer = choice.Controls.ReadInput().Steer;
            var wasSteering = choice.IsSteering;
            choice.IsSteering = Mathf.Abs(steer) > (wasSteering ? SteerToChooseAgain : SteerToChoose);
            if (choice.IsSteering && !wasSteering) race.Choose(choice.Vehicle, models.After(choice.Vehicle.Model, steer > 0f ? 1 : -1));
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
            // Whoever joins while steering does not mean to choose.
            choices.Add(new Choice { Vehicle = vehicle, Controls = controls, IsSteering = true });
            return vehicle;
        }

        /// <summary>What one Player has chosen so far and how they go on.</summary>
        sealed class Choice
        {
            public Vehicle Vehicle;
            public IVehicleControls Controls;
            public bool IsSteering;
        }
    }
}
