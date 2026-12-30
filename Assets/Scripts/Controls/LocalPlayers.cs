using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Controls
{
    /// <summary>The Players on this PC who take part in the Race.</summary>
    public sealed class LocalPlayers : MonoBehaviour
    {
        public const int MostPlayers = 4;

        [SerializeField] Contest race;
        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField] InputActionAsset actions;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        readonly List<PlayerDevices> devices = new List<PlayerDevices>();

        /// <summary>The one that they take part in.</summary>
        public Contest Contest => race;

        /// <summary>In the order in which their Players have joined.</summary>
        public IReadOnlyList<Vehicle> Vehicles => vehicles;

        void OnDestroy()
        {
            foreach (var device in devices) device.Dispose();
        }

        /// <summary>Lets a Player take part as they have chosen in the menu.</summary>
        /// <param name="entrant">Only in a Cup.</param>
        public void Join(PlayerChoice player, CupEntrant? entrant = null)
        {
            devices.Add(new PlayerDevices(actions, player.Share));
            Join(devices[devices.Count - 1], player.Model, player.Marker, entrant, player.Name, player.Team);
        }

        /// <param name="model">The usual one if none is given.</param>
        /// <param name="marker">The first free Player Marker if none is given.</param>
        /// <param name="name">Their Player Name, if they have one.</param>
        /// <param name="team">For Autoball. The smaller one if none is given.</param>
        public Vehicle Join(IVehicleControls controls, VehicleModel model = null, int? marker = null, CupEntrant? entrant = null, string name = "", Team? team = null)
        {
            var vehicle = Instantiate(vehiclePrefab);
            if (model) vehicle.Model = model;
            vehicle.GetComponent<PlayerControls>().DriveWith(controls);
            race.Enter(vehicle, marker, vehicles.Count + 1, entrant, name, team);
            vehicles.Add(vehicle);
            return vehicle;
        }

        /// <summary>Shows a Player their Vehicle that the network game has let in and drives for them.</summary>
        public void Follow(Vehicle vehicle) => vehicles.Add(vehicle);
    }
}
