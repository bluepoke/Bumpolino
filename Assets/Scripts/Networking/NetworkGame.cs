using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Opens or joins a network game in this scene. The Host gives every Player their own Vehicle, no
    /// matter how many of them share a PC. Outside of a network game one Vehicle can be driven alone.
    /// </summary>
    public sealed class NetworkGame : MonoBehaviour
    {
        public const ushort DefaultPort = 7979;
        public const int MostVehicles = 8;
        public const int MostPlayersPerPC = 4;

        const int VehiclesPerRow = 4;

        [SerializeField] NetworkVehicle vehiclePrefab;
        [SerializeField, Tooltip("Driven while there is no network game")]
        GameObject vehicleForDrivingAlone;
        [SerializeField, Tooltip("Where the first Vehicle starts, facing the way it will drive")]
        Transform firstPlace;
        [SerializeField] Vector2 placeSpacing = new Vector2(3.5f, 5.5f);

        readonly Dictionary<int, List<NetworkVehicle>> vehiclesByPC = new Dictionary<int, List<NetworkVehicle>>();
        IVehicleControls[] players = new IVehicleControls[0];
        bool connectionLost;

        public static NetworkGame Current { get; private set; }

        public bool IsRunning { get; private set; }

        /// <summary>True once this PC takes part, false while it is still connecting.</summary>
        public bool IsConnected => IsRunning && (Netcode.IsServerRole || Netcode.LocalConnection.NetworkId.Value > 0);

        /// <summary>Set when the network game has ended without this PC leaving it.</summary>
        public bool WasConnectionLost { get; private set; }

        void Awake()
        {
            Current = this;
            Netcode.OnConnectionEvent += OnConnectionEvent;
        }

        void OnDestroy()
        {
            Netcode.OnConnectionEvent -= OnConnectionEvent;
            Leave();
        }

        /// <param name="playersHere">One entry for each Player on this PC.</param>
        /// <returns>False if the port is taken.</returns>
        public bool Host(ushort port, params IVehicleControls[] playersHere)
        {
            Prepare(playersHere);
            Netcode.StartAsHost(NetworkEndpoint.AnyIpv4.WithPort(port));
            if (!Netcode.Listening())
            {
                Leave();
                return false;
            }
            GiveVehicles(Netcode.LocalConnection.NetworkId, playersHere.Length);
            return true;
        }

        /// <param name="playersHere">One entry for each Player on this PC.</param>
        /// <returns>False if the address is not an IP address.</returns>
        public bool Join(string address, ushort port, params IVehicleControls[] playersHere)
        {
            if (!NetworkEndpoint.TryParse(address, port, out var host)) return false;
            Prepare(playersHere);
            Netcode.Connect(host);
            return true;
        }

        public void Leave()
        {
            if (!IsRunning) return;
            IsRunning = false;
            Netcode.Shutdown();
            vehiclesByPC.Clear();
            if (vehicleForDrivingAlone) vehicleForDrivingAlone.SetActive(true);
        }

        public VehicleInput ReadInput(int player) => player < players.Length ? players[player].ReadInput() : default;

        void Prepare(IVehicleControls[] playersHere)
        {
            Leave();
            players = playersHere;
            connectionLost = WasConnectionLost = false;
            vehicleForDrivingAlone.SetActive(false);
            IsRunning = true;
        }

        void Update()
        {
            if (connectionLost)
            {
                connectionLost = false;
                WasConnectionLost = true;
                Leave();
            }
            if (!IsRunning || !Netcode.IsServerRole) return;

            foreach (var connection in Netcode.AllConnections)
                foreach (var request in Netcode.RPC.Query<JoinRequest>(connection))
                    Admit(connection, request.PlayerCount);
        }

        void OnConnectionEvent(Connection connection, NetcodeConnectionEvent change)
        {
            if (!IsRunning) return;
            if (Netcode.IsServerRole)
            {
                if (change.State == ConnectionState.State.Disconnected) TakeVehicles(change.Id.Value);
            }
            else if (change.State == ConnectionState.State.Connected)
                Netcode.RPC.Invoke(new JoinRequest { PlayerCount = players.Length }, connection);
            // The worlds can't be shut down from within their own event.
            else if (change.State == ConnectionState.State.Disconnected)
                connectionLost = true;
        }

        void Admit(Connection connection, int playerCount)
        {
            var alreadyPlaying = vehiclesByPC.ContainsKey(connection.NetworkId.Value);
            if (alreadyPlaying) return;

            var fits = playerCount >= 1 && playerCount <= MostPlayersPerPC && playerCount <= MostVehicles - TakenPlaces().Count;
            if (fits) GiveVehicles(connection.NetworkId, playerCount);
            else connection.RequestDisconnect();
        }

        void GiveVehicles(NetworkId pc, int playerCount)
        {
            var vehicles = vehiclesByPC[pc.Value] = new List<NetworkVehicle>();
            for (var player = 0; player < playerCount; player++)
            {
                var taken = TakenPlaces();
                var place = Enumerable.Range(0, MostVehicles).First(free => !taken.Contains(free));
                var vehicle = Instantiate(vehiclePrefab, PositionOf(place), firstPlace.rotation);
                vehicle.Assign(place, pc, player);
                vehicles.Add(vehicle);
            }
        }

        void TakeVehicles(int pc)
        {
            if (!vehiclesByPC.Remove(pc, out var vehicles)) return;
            foreach (var vehicle in vehicles) Destroy(vehicle.gameObject);
        }

        HashSet<int> TakenPlaces() =>
            new HashSet<int>(vehiclesByPC.Values.SelectMany(vehicles => vehicles).Select(vehicle => vehicle.Place));

        Vector3 PositionOf(int place) => firstPlace.TransformPoint(new Vector3(
            place % VehiclesPerRow * placeSpacing.x, 0f, -(place / VehiclesPerRow) * placeSpacing.y));
    }
}
