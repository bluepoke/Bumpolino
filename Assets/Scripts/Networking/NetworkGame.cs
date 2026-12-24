using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Opens or joins a network game in this scene. The Host gives every Player their own Vehicle, no
    /// matter how many of them share a PC, and puts the Loose Obstacles of the scene in their places.
    /// Outside of a network game one Vehicle can be driven alone.
    /// </summary>
    public sealed class NetworkGame : MonoBehaviour
    {
        public const ushort DefaultPort = 7979;
        public const int MostVehicles = 8;
        public const int MostPlayersPerPC = LocalPlayers.MostPlayers;

        const int VehiclesPerRow = 4;
        const float RoomForVehicle = 3.4f;

        [SerializeField] NetworkVehicle vehiclePrefab;
        [SerializeField, Tooltip("Driven while there is no network game")]
        GameObject vehicleForDrivingAlone;
        [SerializeField, Tooltip("Where the first Vehicle starts, facing the way it will drive")]
        Transform firstPlace;
        [SerializeField] Vector2 placeSpacing = new Vector2(3.5f, 5.5f);

        readonly Dictionary<int, List<NetworkVehicle>> vehiclesByPC = new Dictionary<int, List<NetworkVehicle>>();
        readonly List<Transform> sharedLooseObstacles = new List<Transform>();
        LooseObstacle[] looseObstaclesForDrivingAlone = new LooseObstacle[0];
        IVehicleControls[] controlsHere = new IVehicleControls[0];
        bool wasAdmitted;
        NetworkGameEnd? endOnNextUpdate;

        public static NetworkGame Current { get; private set; }

        public bool IsRunning { get; private set; }

        /// <summary>True once this PC takes part, false while it is still connecting.</summary>
        public bool IsConnected => IsRunning && (Netcode.IsServerRole || Netcode.LocalConnection.NetworkId.Value > 0);

        /// <summary>The network game has ended, or never began, without this PC leaving it.</summary>
        public event Action<NetworkGameEnd> Ended;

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

        /// <param name="controls">One entry for each Player on this PC.</param>
        /// <returns>False if the port is taken.</returns>
        public bool Host(ushort port, params IVehicleControls[] controls)
        {
            Prepare(controls);
            Netcode.StartAsHost(NetworkEndpoint.AnyIpv4.WithPort(port));
            if (!Netcode.Listening())
            {
                Leave();
                return false;
            }
            foreach (var obstacle in looseObstaclesForDrivingAlone)
                sharedLooseObstacles.Add(Instantiate(obstacle.NetworkVersion, obstacle.StartPose.position, obstacle.StartPose.rotation).transform);
            GiveVehicles(Netcode.LocalConnection.NetworkId, controls.Length);
            return true;
        }

        /// <param name="controls">One entry for each Player on this PC.</param>
        /// <returns>False if the address is not an IP address.</returns>
        public bool Join(string address, ushort port, params IVehicleControls[] controls)
        {
            if (!NetworkEndpoint.TryParse(address, port, out var hostEndpoint)) return false;
            Prepare(controls);
            Netcode.Connect(hostEndpoint);
            return true;
        }

        public void Leave()
        {
            if (!IsRunning) return;
            IsRunning = false;
            Netcode.Shutdown();
            vehiclesByPC.Clear();
            sharedLooseObstacles.Clear();
            ShowWhatIsForDrivingAlone(true);
        }

        public VehicleInput ReadInput(int player) => player < controlsHere.Length ? controlsHere[player].ReadInput() : default;

        void Prepare(IVehicleControls[] controls)
        {
            Leave();
            controlsHere = controls;
            wasAdmitted = false;
            endOnNextUpdate = null;
            looseObstaclesForDrivingAlone = FindObjectsByType<LooseObstacle>();
            ShowWhatIsForDrivingAlone(false);
            IsRunning = true;
        }

        void ShowWhatIsForDrivingAlone(bool visible)
        {
            // They are gone already if the scene is being closed.
            if (vehicleForDrivingAlone) vehicleForDrivingAlone.SetActive(visible);
            foreach (var obstacle in looseObstaclesForDrivingAlone)
                if (obstacle) obstacle.gameObject.SetActive(visible);
        }

        void Update()
        {
            if (!IsRunning) return;
            if (endOnNextUpdate is { } end)
            {
                Leave();
                Ended?.Invoke(end);
                return;
            }
            if (!Netcode.IsServerRole)
            {
                wasAdmitted = wasAdmitted || FindObjectsByType<NetworkVehicle>().Any(vehicle => vehicle.IsDrivenHere);
                return;
            }

            foreach (var connection in Netcode.AllConnections)
                foreach (var request in Netcode.RPC.Query<JoinRequest>(connection))
                    Admit(connection, request.PlayerCount);
        }

        void OnConnectionEvent(Connection connection, NetcodeConnectionEvent change)
        {
            if (!IsRunning) return;
            if (Netcode.IsServerRole)
            {
                if (change.State == ConnectionState.State.Disconnected) RemoveVehicles(change.Id.Value);
            }
            else if (change.State == ConnectionState.State.Connected)
                Netcode.RPC.Invoke(new JoinRequest { PlayerCount = controlsHere.Length }, connection);
            // The worlds can't be shut down from within their own event.
            else if (change.State == ConnectionState.State.Disconnected)
                endOnNextUpdate = EndAfter(change.DisconnectReason);
        }

        NetworkGameEnd EndAfter(NetworkStreamDisconnectReason reason) => reason switch
        {
            NetworkStreamDisconnectReason.MaxConnectionAttempts => NetworkGameEnd.HostNotFound,
            NetworkStreamDisconnectReason.BadProtocolVersion => NetworkGameEnd.DifferentVersion,
            // The Host only turns away a PC whose Players don't fit in.
            NetworkStreamDisconnectReason.ClosedByRemote when !wasAdmitted => NetworkGameEnd.NoRoom,
            _ => NetworkGameEnd.ConnectionLost
        };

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
                var place = FreePlace();
                var vehicle = Instantiate(vehiclePrefab, PositionOf(place), firstPlace.rotation);
                vehicle.Assign(place, pc, player);
                vehicles.Add(vehicle);
            }
        }

        /// <summary>The first one that nothing stands on, or else the one with the most room.</summary>
        int FreePlace()
        {
            var taken = TakenPlaces();
            var inTheWay = vehiclesByPC.Values.SelectMany(vehicles => vehicles).Select(vehicle => vehicle.transform)
                .Concat(sharedLooseObstacles).Select(thing => thing.position).ToArray();
            return Enumerable.Range(0, MostVehicles).Where(place => !taken.Contains(place))
                .OrderByDescending(place => inTheWay.Select(position => Vector3.Distance(position, PositionOf(place)))
                    .Append(RoomForVehicle).Min())
                .First();
        }

        void RemoveVehicles(int pc)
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
