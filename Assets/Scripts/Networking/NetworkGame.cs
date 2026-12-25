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
    /// matter how many of them share a PC, and shares the loose and moving Obstacles and the Power-Up Crates of the scene
    /// with all PCs.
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
        readonly List<NetworkVehicle> botVehicles = new List<NetworkVehicle>();
        readonly List<Transform> sharedObstacles = new List<Transform>();
        (GameObject thing, GameObject networkVersion, Pose pose)[] thingsForDrivingAlone = { };
        IVehicleControls[] controlsHere = new IVehicleControls[0];
        bool wasAdmitted;
        NetworkGameEnd? endOnNextUpdate;
        Track trackForBots;
        BotLevel botLevel;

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
            foreach (var (_, networkVersion, pose) in thingsForDrivingAlone)
            {
                var shared = Instantiate(networkVersion, pose.position, pose.rotation);
                if (shared.GetComponent<Obstacle>()) sharedObstacles.Add(shared.transform);
            }
            GiveVehicles(Netcode.LocalConnection.NetworkId, controls.Length);
            return true;
        }

        /// <summary>From now on Bots take all places that no Player needs. Only the Host decides this.</summary>
        public void FillWithBots(Track track, BotLevel level)
        {
            if (!IsRunning || !Netcode.IsServerRole) throw new InvalidOperationException("Only the Host has Bots");
            while (botVehicles.Count > 0) RemoveBot();
            trackForBots = track;
            botLevel = level;
            AddBots();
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
            botVehicles.Clear();
            trackForBots = null;
            sharedObstacles.Clear();
            ShowWhatIsForDrivingAlone(true);
        }

        public VehicleInput ReadInput(int player) => player < controlsHere.Length ? controlsHere[player].ReadInput() : default;

        void Prepare(IVehicleControls[] controls)
        {
            Leave();
            controlsHere = controls;
            wasAdmitted = false;
            endOnNextUpdate = null;
            thingsForDrivingAlone = FindObjectsByType<Obstacle>()
                .Select(obstacle => (obstacle.gameObject, obstacle.NetworkVersion, obstacle.StartPose))
                .Concat(FindObjectsByType<PowerUpCrate>().Select(crate => (crate.gameObject, crate.NetworkVersion, new Pose(crate.transform.position, crate.transform.rotation))))
                .Where(thing => thing.NetworkVersion).ToArray();
            foreach (var slick in FindObjectsByType<OilSlick>()) Destroy(slick.gameObject);
            ShowWhatIsForDrivingAlone(false);
            IsRunning = true;
        }

        void ShowWhatIsForDrivingAlone(bool visible)
        {
            // They are gone already if the scene is being closed.
            if (vehicleForDrivingAlone) vehicleForDrivingAlone.SetActive(visible);
            foreach (var (thing, _, _) in thingsForDrivingAlone)
                if (thing) thing.SetActive(visible);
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

            if (!TryGiveVehicles(connection.NetworkId, playerCount)) connection.RequestDisconnect();
        }

        /// <summary>Lets the Players of a PC take part. Bots make room for them.</summary>
        /// <returns>False if there are too many.</returns>
        bool TryGiveVehicles(NetworkId pc, int playerCount)
        {
            var takenByPlayers = vehiclesByPC.Values.Sum(vehicles => vehicles.Count);
            if (playerCount < 1 || playerCount > MostPlayersPerPC || playerCount > MostVehicles - takenByPlayers) return false;

            while (playerCount > MostVehicles - TakenPlaces().Count) RemoveBot();
            GiveVehicles(pc, playerCount);
            return true;
        }

        void AddBots()
        {
            if (!trackForBots) return;
            while (TakenPlaces().Count < MostVehicles)
            {
                var place = FreePlace();
                var vehicle = Instantiate(vehiclePrefab, PositionOf(place), firstPlace.rotation);
                vehicle.AssignToBot(place, new Bot(vehicle.GetComponent<Vehicle>(), trackForBots, botLevel, UnityEngine.Random.Range(0, int.MaxValue)));
                botVehicles.Add(vehicle);
            }
        }

        /// <summary>The one whose place has the most room for a Player.</summary>
        void RemoveBot()
        {
            var leaving = botVehicles.OrderByDescending(bot => RoomAt(bot.Place, bot)).First();
            botVehicles.Remove(leaving);
            Destroy(leaving.gameObject);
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
            return Enumerable.Range(0, MostVehicles).Where(place => !taken.Contains(place)).OrderByDescending(place => RoomAt(place)).First();
        }

        /// <summary>m to the nearest thing that is in the way, at the most as many as a Vehicle needs.</summary>
        float RoomAt(int place, NetworkVehicle leaving = null) => AllVehicles.Where(vehicle => vehicle != leaving)
            .Select(vehicle => vehicle.transform).Concat(sharedObstacles)
            .Select(thing => Vector3.Distance(thing.position, PositionOf(place))).Append(RoomForVehicle).Min();

        void RemoveVehicles(int pc)
        {
            if (!vehiclesByPC.Remove(pc, out var vehicles)) return;
            foreach (var vehicle in vehicles) Destroy(vehicle.gameObject);
            AddBots();
        }

        HashSet<int> TakenPlaces() =>
            new HashSet<int>(AllVehicles.Select(vehicle => vehicle.Place));

        IEnumerable<NetworkVehicle> AllVehicles => vehiclesByPC.Values.SelectMany(vehicles => vehicles).Concat(botVehicles);

        Vector3 PositionOf(int place) => firstPlace.TransformPoint(new Vector3(
            place % VehiclesPerRow * placeSpacing.x, 0f, -(place / VehiclesPerRow) * placeSpacing.y));
    }
}
