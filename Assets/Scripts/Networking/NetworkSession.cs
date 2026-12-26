using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Keeps the PCs of a network game together, in the menu and on the Track. The Host keeps the lobby and tells every PC
    /// what it looks like and in which Race it takes part. Each PC goes there by itself and says when it has arrived.
    /// Only then the Host shares the Vehicles with it.
    /// </summary>
    public sealed class NetworkSession : NetworkPlay
    {
        const ushort FirstPort = 7979;
        const int Ports = 8;
        const float SecondsBetweenNews = 0.1f;

        // Long enough for a slow PC. Whoever takes longer finds the Race underway.
        const float LongestWaitForTracks = 20f;
        const float LongestWaitForVehiclesToGo = 1f;

        [SerializeField] NetworkVehicle vehiclePrefab;
        [SerializeField] NetworkRace racePrefab;
        [SerializeField] VehicleModels models;
        [SerializeField] InputActionAsset actions;
        [SerializeField, Tooltip("All other prefabs that the Host shares. Netcode only knows them as long as they are loaded")] GameObject[] sharedPrefabs;

        // Of the Host.
        readonly Dictionary<int, int> answered = new Dictionary<int, int>();
        readonly Dictionary<int, LobbyMessage> lastNews = new Dictionary<int, LobbyMessage>();
        readonly HashSet<int> racing = new HashSet<int>();
        readonly HashSet<int> onTrack = new HashSet<int>();
        Lobby lobby;
        LanBeacon beacon;
        ushort port;
        float newsAt;

        // Of every PC.
        readonly List<PlayerChoice> playersHere = new List<PlayerChoice>();
        PlayerDevices[] devices = new PlayerDevices[0];
        LobbyPlayer[] told;
        LobbyMessage news;
        LobbyPlayer[] players = new LobbyPlayer[0];
        GameOptions options;
        bool isRunning;
        bool isHost;
        bool isAdmitted;
        int messagesSent;
        int raceNumber;
        int raceShown;
        bool isTravelling;
        int vehiclesFollowed;
        NetworkGameEnd? endOnNextUpdate;
        NetworkGameEnd? lastEnd;
        LanSearch search;
        int lastLook;

        public override bool IsJoining => isRunning && !isAdmitted;

        public override bool IsInLobby => isRunning && isAdmitted;

        public override bool IsHost => isRunning && isHost;

        public override bool IsMissingRace => !isHost && news.IsRaceRunning && news.Race == 0;

        public override IReadOnlyList<LobbyPlayer> Players => players;

        public override bool AreAllReady => players.Length > 0 && players.All(player => player.IsReady);

        public override GameOptions Options => options;

        public override NetworkGameEnd? LastEnd => lastEnd;

        public override IReadOnlyList<LanGame> LanGames => search?.Games ?? new LanGame[0];

        /// <summary>The number of this PC in the lobby.</summary>
        static int Here => Netcode.LocalConnection.NetworkId.Value;

        void Awake()
        {
            // It comes along to the Track and back, so there is one already when the menu opens again.
            if (Current)
            {
                Destroy(gameObject);
                return;
            }
            Current = this;
            DontDestroyOnLoad(gameObject);
            Netcode.OnConnectionEvent += OnConnectionEvent;
        }

        void OnDestroy()
        {
            if (Current != this) return;
            Netcode.OnConnectionEvent -= OnConnectionEvent;
            Close();
            search?.Dispose();
            Current = null;
        }

        public override void LookForLanGames()
        {
            search ??= new LanSearch();
            search.Update(Time.realtimeSinceStartup);
            lastLook = Time.frameCount;
        }

        public override bool Open(PlayerChoices choices, GameOptions newOptions)
        {
            Leave();
            lastEnd = null;
            for (var i = 0; i < Ports; i++)
            {
                port = (ushort)(FirstPort + i);
                if (!IsFree(port)) continue;
                var own = Netcode.StartAsHost(NetworkEndpoint.AnyIpv4.WithPort(port));
                if (!Netcode.Listening())
                {
                    Netcode.Shutdown();
                    continue;
                }
                own.EnableGhostReplication(true);
                isRunning = isHost = isAdmitted = true;
                lobby = new Lobby();
                options = newOptions;
                beacon = LanBeacon.TryOpen();
                if (beacon == null) Debug.LogWarning("Others on the LAN can't find this game");
                Share(choices);
                return true;
            }
            lastEnd = NetworkGameEnd.CannotOpen;
            return false;
        }

        public override void Join(LanGame game)
        {
            Leave();
            lastEnd = null;
            if (!NetworkEndpoint.TryParse(game.Address, game.Port, out var host))
            {
                lastEnd = NetworkGameEnd.HostNotFound;
                return;
            }
            isRunning = true;
            Netcode.Connect(host);
        }

        public override void Leave()
        {
            var wasOnTrack = raceShown != 0 || isTravelling;
            if (wasOnTrack) HideTrack();
            Close();
            if (wasOnTrack) RaceSetup.GoToMenu();
        }

        void Close()
        {
            if (!isRunning) return;
            StopAllCoroutines();
            isRunning = isHost = isAdmitted = isTravelling = false;
            Netcode.Shutdown();
            beacon?.Dispose();
            beacon = null;
            lobby = null;
            options = null;
            told = null;
            news = default;
            players = new LobbyPlayer[0];
            answered.Clear();
            lastNews.Clear();
            racing.Clear();
            onTrack.Clear();
            messagesSent = raceNumber = raceShown = 0;
            endOnNextUpdate = null;
            ReleaseDevices();
        }

        public override void Share(PlayerChoices choices)
        {
            playersHere.Clear();
            playersHere.AddRange(choices.Players);
            if (!isRunning || !isHost && Netcode.LocalConnection.GetConnectionState() != ConnectionState.State.Connected)
            {
                choices.Settle(null, new int[0]);
                return;
            }

            var wishes = playersHere.Select(Describe).ToArray();
            if (told == null || !wishes.SequenceEqual(told))
            {
                told = wishes;
                messagesSent++;
                if (!isHost) Netcode.RPC.Invoke(new PlayersMessage { Number = messagesSent, Players = wishes.ToMessage() }, Netcode.LocalConnection);
                // Stays the Host even if nobody plays there for the moment.
                else if (!lobby.TrySettle(Here, wishes)) lobby.Leave(Here);
            }
            if (isHost) players = lobby.Players.ToArray();
            if (!isAdmitted) return;

            var others = players.Where(player => player.PC != Here).Select(player => player.Marker).ToArray();
            var isUpToDate = isHost || news.Answered == messagesSent;
            choices.Settle(isUpToDate ? players.Where(player => player.PC == Here).Select(player => player.Marker).ToArray() : null, others);
            if (isUpToDate) told = choices.Players.Select(Describe).ToArray();
        }

        public override void StartRace()
        {
            if (!IsHost || lobby.Players.Count == 0) return;
            racing.Clear();
            racing.UnionWith(lobby.ReadyPCs);
            onTrack.Clear();
            raceNumber++;
            TellNews();
        }

        public override void EndRace()
        {
            if (!IsHost) return;
            racing.Clear();
            TellNews();
        }

        LobbyPlayer Describe(PlayerChoice player) =>
            new LobbyPlayer { Model = models.All.ToList().IndexOf(player.Model), Marker = player.Marker, IsReady = player.IsReady };

        void Update()
        {
            if (search != null && Time.frameCount > lastLook + 1)
            {
                search.Dispose();
                search = null;
            }
            if (!isRunning) return;
            if (endOnNextUpdate is { } end)
            {
                Leave();
                lastEnd = end;
                return;
            }

            if (isHost) KeepLobby();
            else ReadNews();
            if (!isRunning) return;
            var race = isHost ? racing.Count > 0 ? raceNumber : 0 : news.Race;
            if (!isTravelling && race != raceShown) StartCoroutine(race == 0 ? GoToMenu() : GoToTrack(race));
            if (raceShown != 0 && !isTravelling && vehiclesFollowed < devices.Length) FollowNextVehicle();
        }

        void KeepLobby()
        {
            foreach (var connection in Netcode.AllConnections)
            {
                var pc = connection.NetworkId.Value;
                if (pc == Here) continue;
                foreach (var message in Netcode.RPC.Query<PlayersMessage>(connection))
                {
                    if (!lobby.TrySettle(pc, message.Players.ToPlayers()))
                    {
                        if (!answered.ContainsKey(pc))
                        {
                            connection.RequestDisconnect();
                            continue;
                        }
                        // Nobody plays there for the moment, or somebody else was faster in taking the place.
                        lobby.Leave(pc);
                    }
                    answered[pc] = message.Number;
                }
                foreach (var message in Netcode.RPC.Query<TrackLoadedMessage>(connection))
                {
                    if (message.Race != raceNumber || !racing.Contains(pc)) continue;
                    connection.EnableGhostReplication(true);
                    onTrack.Add(pc);
                }
            }
            beacon?.Answer(new LanGame(Environment.MachineName, "", port, lobby.Players.Count, racing.Count > 0));
            if (Time.realtimeSinceStartup >= newsAt) TellNews();
        }

        /// <summary>Tells each PC in the lobby what has changed.</summary>
        void TellNews()
        {
            newsAt = Time.realtimeSinceStartup + SecondsBetweenNews;
            players = lobby.Players.ToArray();
            foreach (var connection in Netcode.AllConnections)
            {
                var pc = connection.NetworkId.Value;
                if (!answered.TryGetValue(pc, out var number)) continue;
                var message = new LobbyMessage
                {
                    Answered = number,
                    Players = players.ToMessage(),
                    Track = options.Track,
                    Laps = options.Laps,
                    Bots = (int?)options.Bots ?? -1,
                    HasRefuelling = options.HasRefuelling,
                    IsRaceRunning = racing.Count > 0,
                    Race = racing.Contains(pc) ? raceNumber : 0
                };
                if (lastNews.TryGetValue(pc, out var last) && message.IsSameAs(last)) continue;
                // It is about to leave this Track. Nothing of it may arrive on the next one.
                if (last.Race != 0 && last.Race != message.Race) connection.EnableGhostReplication(false);
                lastNews[pc] = message;
                Netcode.RPC.Invoke(message, connection);
            }
        }

        void ReadNews()
        {
            foreach (var message in Netcode.RPC.Query<LobbyMessage>())
            {
                news = message;
                isAdmitted = true;
                players = message.Players.ToPlayers();
                options = new GameOptions
                {
                    Track = message.Track.ToString(),
                    Laps = message.Laps,
                    Bots = message.Bots < 0 ? null : (BotLevel)message.Bots,
                    HasRefuelling = message.HasRefuelling
                };
            }
        }

        void OnConnectionEvent(Connection connection, NetcodeConnectionEvent change)
        {
            if (!isRunning || change.State != ConnectionState.State.Disconnected) return;
            // The worlds can't be shut down from within their own event.
            if (!isHost)
            {
                endOnNextUpdate = Disconnection.Explain(change.DisconnectReason, isAdmitted);
                if (raceShown != 0) HideTrack();
            }
            else
            {
                var pc = change.Id.Value;
                lobby.Leave(pc);
                answered.Remove(pc);
                lastNews.Remove(pc);
                racing.Remove(pc);
                onTrack.Remove(pc);
            }
        }

        IEnumerator GoToMenu()
        {
            isTravelling = true;
            yield return LetVehiclesGo();
            yield return SceneManager.LoadSceneAsync(RaceSetup.Menu);
            ReleaseDevices();
            raceShown = 0;
            isTravelling = false;
        }

        IEnumerator GoToTrack(int race)
        {
            if (!Application.CanStreamedLevelBeLoaded(options.Track))
            {
                endOnNextUpdate = NetworkGameEnd.DifferentVersion;
                yield break;
            }
            isTravelling = true;
            vehiclesFollowed = 0;
            yield return LetVehiclesGo();
            RaceSetup.Current = new RaceSetup(playersHere.ToArray(), options, isShared: true);
            yield return SceneManager.LoadSceneAsync(options.Track);
            // So that the Track has set itself up.
            yield return null;
            ReleaseDevices();
            NetworkVehicle.ControlsHere = devices = playersHere.Select(player => new PlayerDevices(actions, player.Share)).ToArray();
            var things = new SharedThings();
            things.Show(false);
            if (isHost)
            {
                var waitsUntil = Time.realtimeSinceStartup + LongestWaitForTracks;
                yield return new WaitUntil(() => racing.All(pc => pc == Here || onTrack.Contains(pc)) || Time.realtimeSinceStartup > waitsUntil);
                Populate(things);
            }
            else if (Netcode.LocalConnection.IsValid())
            {
                Netcode.LocalConnection.EnableGhostReplication(true);
                Netcode.RPC.Invoke(new TrackLoadedMessage { Race = race }, Netcode.LocalConnection);
            }
            raceShown = race;
            isTravelling = false;
        }

        /// <summary>The Host still has them until it leaves the Track, but the other PCs may not remove them on their own.</summary>
        IEnumerator LetVehiclesGo()
        {
            if (isHost || !Netcode.LocalConnection.IsValid()) yield break;
            if (raceShown != 0) HideTrack();
            Netcode.LocalConnection.EnableGhostReplication(false);
            var waitsUntil = Time.realtimeSinceStartup + LongestWaitForVehiclesToGo;
            yield return new WaitUntil(() => FindAnyObjectByType<GhostObject>(FindObjectsInactive.Include) == null || Time.realtimeSinceStartup > waitsUntil);
        }

        /// <summary>The Vehicles vanish before the next scene is there. By then nobody may look for them any more.</summary>
        static void HideTrack()
        {
            foreach (var thing in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!thing.GetComponent<GhostObject>()) thing.SetActive(false);
        }

        /// <summary>Puts everything on the Track that the Host shares with the other PCs.</summary>
        void Populate(SharedThings things)
        {
            var race = FindAnyObjectByType<Race>();
            things.Share();
            race.LookForObstacles();
            Instantiate(racePrefab);

            var everybody = lobby.Players;
            for (var i = 0; i < everybody.Count; i++)
            {
                var player = everybody[i];
                if (!racing.Contains(player.PC)) continue;
                var vehicle = LetIn(race, models.All[Mathf.Clamp(player.Model, 0, models.All.Count - 1)], player.Marker, i + 1);
                var numberAtPC = everybody.Take(i).Count(other => other.PC == player.PC);
                vehicle.Assign(player.Marker, new NetworkId { Value = player.PC }, numberAtPC);
            }
            if (options.Bots is not { } level) return;

            // The front of the grid does not always look the same.
            var model = models.All[UnityEngine.Random.Range(0, models.All.Count)];
            while (race.HasRoom)
            {
                var vehicle = LetIn(race, model, null, null);
                var driven = vehicle.GetComponent<Vehicle>();
                vehicle.AssignToBot(race.MarkerOf(driven), new Bot(driven, race.Track, level, UnityEngine.Random.Range(0, int.MaxValue), race));
                model = models.After(model, 1);
            }
        }

        NetworkVehicle LetIn(Race race, VehicleModel model, int? marker, int? playerNumber)
        {
            var vehicle = Instantiate(vehiclePrefab);
            var driven = vehicle.GetComponent<Vehicle>();
            driven.Model = model;
            race.Enter(driven, marker, playerNumber);
            vehicle.DescribeForRace(playerNumber);
            return vehicle;
        }

        /// <summary>Shows the Players here their Vehicles as they arrive, but in the same order as in the menu.</summary>
        void FollowNextVehicle()
        {
            var next = FindObjectsByType<NetworkVehicle>().FirstOrDefault(vehicle => vehicle.didStart && vehicle.IsDrivenHere && vehicle.LocalPlayer == vehiclesFollowed);
            if (!next) return;
            vehiclesFollowed++;
            FindAnyObjectByType<LocalPlayers>().Follow(next.GetComponent<Vehicle>());
        }

        void ReleaseDevices()
        {
            NetworkVehicle.ControlsHere = new IVehicleControls[0];
            foreach (var device in devices) device.Dispose();
            devices = new PlayerDevices[0];
        }

        /// <summary>Asked beforehand, because Netcode reports a port that is taken as an error.</summary>
        static bool IsFree(ushort port)
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                socket.Bind(new IPEndPoint(IPAddress.Any, port));
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }
    }
}
