using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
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
    /// Only then the Host shares the Vehicles with it. A game on the Server does the same as a Host, but without Players
    /// of its own, and does what the Leader wants.
    /// </summary>
    public sealed class NetworkSession : NetworkPlay
    {
        const ushort FirstPort = 7979;
        const int Ports = 8;
        const float SecondsBetweenNews = 0.1f;

        // Long enough for a slow PC. Whoever takes longer finds the Race underway.
        const float LongestWaitForTracks = 20f;
        const float LongestWaitForVehiclesToGo = 1f;

        // Whoever says nothing or was refused must not stay. A little longer, so that they learn why.
        const float LongestStayOutside = 20f;
        const float SecondsToReadRefusal = 2f;

        [SerializeField] NetworkVehicle vehiclePrefab;
        [SerializeField] NetworkRace racePrefab;
        [SerializeField] VehicleModels models;
        [SerializeField] InputActionAsset actions;
        [SerializeField, Tooltip("All other prefabs that the Host shares. Netcode only knows them as long as they are loaded")] GameObject[] sharedPrefabs;

        // Of the Host and the Server.
        readonly Dictionary<int, int> answered = new Dictionary<int, int>();
        readonly Dictionary<int, LobbyMessage> lastNews = new Dictionary<int, LobbyMessage>();
        readonly HashSet<int> racing = new HashSet<int>();
        readonly HashSet<int> onTrack = new HashSet<int>();
        readonly Dictionary<int, string> idsOfPCs = new Dictionary<int, string>();
        Lobby lobby;
        Cup cup;
        Weather weather;
        LanBeacon beacon;
        ushort port;
        float newsAt;

        // Only of the Server.
        readonly Dictionary<int, PlayersMessage> waiting = new Dictionary<int, PlayersMessage>();
        readonly Dictionary<int, float> outsideUntil = new Dictionary<int, float>();
        readonly HashSet<string> cupPCs = new HashSet<string>();
        CodeCheck check;
        Cup interruptedCup;
        string idOfServerGame = "";
        bool isServer;
        bool isRaceWanted;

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
        bool isOnTheWay;
        int vehiclesFollowed;
        NetworkGameEnd? endOnNextUpdate;
        NetworkGameEnd? lastEnd;
        LanSearch search;
        int lastLook;

        // Of a PC in a game on the Server.
        ServerList server;
        int lastLookAtServer;
        Task<WayToGame> way;
        CancellationTokenSource creation;
        string gameId = "";
        string gameName = "";
        string joinCode = "";
        GameOptions ownOptions;
        LeadMessage? optionsSent;

        public override bool IsJoining => way != null || isRunning && !isAdmitted;

        public override bool IsInLobby => isRunning && isAdmitted;

        public override bool IsLeader => IsInLobby && !isServer && LeadingPC == Here;

        public override (int number, string name)? Leader
        {
            get
            {
                var number = Array.FindIndex(players, player => player.PC == LeadingPC);
                return number < 0 ? null : (number + 1, players[number].Name);
            }
        }

        public override bool IsOnServer => gameId != "";

        public override string GameName => gameName;

        public override string JoinCode => joinCode;

        /// <summary>Whether a game on the Server has a Race at the moment.</summary>
        internal bool IsRaceRunning => racing.Count > 0;

        /// <summary>How many are in this game on the Server, also without Players.</summary>
        internal int PCs => answered.Count;

        int LeadingPC => !isHost ? news.Leader : !isServer ? Here : IsRaceRunning ? lobby.LeaderAmong(racing) : lobby.Leader;

        public override bool IsMissingRace => !isHost && news.IsRaceRunning && news.Race == 0;

        public override bool IsTravelling => isRunning && (isOnTheWay || RaceHere != raceShown);

        public override IReadOnlyList<LobbyPlayer> Players => players;

        public override bool AreAllReady => players.Length > 0 && players.All(player => player.IsReady);

        public override GameOptions Options => options;

        public override NetworkGameEnd? LastEnd => lastEnd;

        public override IReadOnlyList<OpenGame> LanGames => search?.Games ?? new OpenGame[0];

        public override IReadOnlyList<OpenGame> ServerGames => server is { IsKnown: true } ? server.Games : null;

        public override NetworkGameEnd? ServerProblem => server?.Problem;

        /// <summary>The number of the Race that this PC should take part in. 0 for the menu.</summary>
        int RaceHere => !isHost ? news.Race : racing.Count > 0 ? raceNumber : 0;

        /// <summary>The Host tells the others that of the Cup as an option.</summary>
        string NextVenue => cup?.Venue ?? options.Venue;

        /// <summary>The number of this PC in the lobby. 0 on the Server.</summary>
        static int Here => Netcode.LocalConnection.IsValid() ? Netcode.LocalConnection.NetworkId.Value : 0;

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

        public override void LookForServerGames()
        {
            server ??= new ServerList();
            server.Update(Time.realtimeSinceStartup);
            lastLookAtServer = Time.frameCount;
        }

        public override void Create(string name, string newJoinCode, GameOptions newOptions)
        {
            Leave();
            (gameName, joinCode, ownOptions) = (name, newJoinCode, newOptions);
            creation = new CancellationTokenSource();
            way = ServerList.Create(name, newJoinCode, creation.Token);
        }

        /// <summary>Runs a game on the Server, for others only.</summary>
        /// <param name="id">Whoever wants to join has to know it. Empty if it doesn't matter.</param>
        /// <param name="newJoinCode">Empty if everybody can join.</param>
        /// <returns>False if that is not possible.</returns>
        public bool Serve(ushort newPort, string id, string newJoinCode)
        {
            Leave();
            if (!Netcode.Listen(NetworkEndpoint.AnyIpv4.WithPort(newPort)))
            {
                Netcode.Shutdown();
                return false;
            }
            isRunning = isHost = isServer = isAdmitted = true;
            port = newPort;
            lobby = new Lobby();
            check = new CodeCheck(newJoinCode);
            idOfServerGame = id;
            options = new GameOptions { Track = Tracks.FirstOrDefault() ?? "", Arena = Arenas.FirstOrDefault() ?? "" };
            return true;
        }

        public override bool Open(PlayerChoices choices, GameOptions newOptions)
        {
            Leave();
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
                idsOfPCs[Here] = GameOptions.IdOfPC;
                options = newOptions;
                beacon = LanBeacon.TryOpen();
                if (beacon == null) Debug.LogWarning("Others on the LAN can't find this game");
                Share(choices);
                return true;
            }
            lastEnd = NetworkGameEnd.CannotOpen;
            return false;
        }

        public override void Join(OpenGame game, string newJoinCode = "")
        {
            Leave();
            if (game.IsOnServer)
            {
                (gameName, joinCode) = (game.Name, !game.IsProtected ? "" : newJoinCode != "" ? newJoinCode : GameOptions.JoinCodeFor(game.Id));
                way = ServerList.FindWay(game);
                return;
            }
            if (!NetworkEndpoint.TryParse(game.Address, game.Port, out var host))
            {
                lastEnd = NetworkGameEnd.HostNotFound;
                return;
            }
            isRunning = true;
            Netcode.Connect(host);
        }

        /// <summary>Connects as soon as the way to the game on the Server is known.</summary>
        void SetOut()
        {
            if (way is not { IsCompleted: true }) return;
            var found = way.Status == TaskStatus.RanToCompletion ? way.Result : new WayToGame { Problem = NetworkGameEnd.ServerNotFound };
            way = null;
            creation = null;
            if (found.Problem is { } problem || !NetworkEndpoint.TryParse(found.Address, found.Port, out var address))
            {
                Leave();
                lastEnd = found.Problem ?? NetworkGameEnd.ServerNotFound;
                return;
            }
            gameId = found.GameId;
            isRunning = true;
            Netcode.Connect(address);
        }

        public override void Leave()
        {
            lastEnd = null;
            var wasOnTrack = raceShown != 0 || isOnTheWay;
            if (wasOnTrack) HideTrack();
            Close();
            if (wasOnTrack) RaceSetup.GoToMenu();
        }

        void Close()
        {
            // Or else a game that nobody has seen would keep its name for a while.
            creation?.Cancel();
            creation = null;
            way = null;
            gameId = gameName = joinCode = "";
            ownOptions = null;
            optionsSent = null;
            if (!isRunning) return;
            StopAllCoroutines();
            isRunning = isHost = isServer = isAdmitted = isOnTheWay = isRaceWanted = false;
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
            idsOfPCs.Clear();
            waiting.Clear();
            outsideUntil.Clear();
            check = null;
            cup = interruptedCup = null;
            cupPCs.Clear();
            idOfServerGame = "";
            messagesSent = raceNumber = raceShown = 0;
            endOnNextUpdate = null;
            ReleaseDevices();
        }

        public override void Share(PlayerChoices choices)
        {
            playersHere.Clear();
            playersHere.AddRange(choices.Players);
            if (isServer) return;
            if (!isRunning || !isHost && Netcode.LocalConnection.GetConnectionState() != ConnectionState.State.Connected)
            {
                choices.Settle(null, new LobbyPlayer[0]);
                return;
            }

            var wishes = playersHere.Select(Describe).ToArray();
            if (told == null || !wishes.SequenceEqual(told))
            {
                told = wishes;
                messagesSent++;
                if (!isHost) Netcode.RPC.Invoke(new PlayersMessage { Number = messagesSent, Players = wishes.ToMessage(), IdOfPC = GameOptions.IdOfPC, JoinCode = joinCode, Game = gameId }, Netcode.LocalConnection);
                // Stays the Host even if nobody plays there for the moment.
                else if (!lobby.TrySettle(Here, wishes)) lobby.Leave(Here);
            }
            if (isHost) players = lobby.Players.ToArray();
            if (!isAdmitted) return;

            var others = players.Where(player => player.PC != Here).ToArray();
            var isUpToDate = isHost || news.Answered == messagesSent;
            choices.Settle(isUpToDate ? players.Where(player => player.PC == Here).ToArray() : null, others);
            if (isUpToDate) told = choices.Players.Select(Describe).ToArray();
        }

        public override void StartRace(Cup newCup)
        {
            if (!IsLeader || IsTravelling) return;
            if (isHost) StartRaceForAll(newCup);
            else Lead(LeaderWish.StartRace);
        }

        void Lead(LeaderWish wish)
        {
            var message = new LeadMessage { Wish = wish, Options = SentOptions.Of(options, options.Venue) };
            if (wish == LeaderWish.SetOptions)
            {
                if (message.Equals(optionsSent)) return;
                optionsSent = message;
            }
            Netcode.RPC.Invoke(message, Netcode.LocalConnection);
        }

        void StartRaceForAll(Cup newCup)
        {
            if (newCup != cup && newCup != interruptedCup) cupPCs.Clear();
            cup = newCup;
            interruptedCup = null;
            if (lobby.Players.Count == 0) return;
            racing.Clear();
            racing.UnionWith(lobby.ReadyPCs);
            // Somebody may have left since the last game. In the menu they see why it can't go on.
            if (StartProblem != null)
            {
                EndRaceForAll();
                return;
            }
            if (cup != null) cupPCs.UnionWith(racing.Select(pc => idsOfPCs[pc]));
            onTrack.Clear();
            weather = RaceSetup.DrawWeather(options, cup);
            raceNumber++;
            TellNews();
        }

        /// <summary>Why those who are going to take part can't start the contest. Null if they can.</summary>
        StartProblem? StartProblem =>
            ContestRules.ProblemWith(options.Contest, lobby.Players.Where(player => racing.Contains(player.PC)).Select(player => player.Team ?? default).ToArray(), options.Bots != null);

        public override void EndRace()
        {
            if (!IsLeader) return;
            if (isHost) EndRaceForAll();
            else Lead(LeaderWish.EndRace);
        }

        void EndRaceForAll()
        {
            cup = null;
            racing.Clear();
            TellNews();
        }

        LobbyPlayer Describe(PlayerChoice player) =>
            new LobbyPlayer { Model = models.NumberOf(player.Model), Marker = player.Marker, Team = player.WantedTeam, IsReady = player.IsReady, Name = player.Name };

        void Update()
        {
            if (search != null && Time.frameCount > lastLook + 1)
            {
                search.Dispose();
                search = null;
            }
            if (server != null && Time.frameCount > lastLookAtServer + 1) server = null;
            SetOut();
            if (!isRunning) return;
            if (endOnNextUpdate is { } end)
            {
                if (end == NetworkGameEnd.WrongJoinCode && GameOptions.JoinCodeFor(gameId) != "") GameOptions.RememberJoinCode(gameId, "");
                Leave();
                lastEnd = end;
                return;
            }

            if (isHost) KeepLobby();
            else ReadNews();
            if (isServer) FollowLeader();
            else if (!isHost && IsLeader && !news.IsRaceRunning) Lead(LeaderWish.SetOptions);
            if (!isOnTheWay && RaceHere != raceShown) StartCoroutine(RaceHere == 0 ? GoToMenu() : GoToTrack(RaceHere));
            if (raceShown != 0 && !isOnTheWay && vehiclesFollowed < devices.Length) FollowNextVehicle();
        }

        void KeepLobby()
        {
            foreach (var connection in Netcode.AllConnections)
            {
                var pc = connection.NetworkId.Value;
                if (pc == Here) continue;
                if (isServer && !answered.ContainsKey(pc)) Guard(connection);
                foreach (var message in Netcode.RPC.Query<PlayersMessage>(connection))
                {
                    if (isServer && !answered.ContainsKey(pc))
                    {
                        waiting[pc] = message;
                        continue;
                    }
                    // It was changed too late. The PC says it again when it is back in the menu.
                    if (racing.Contains(pc)) continue;
                    if (!TryAccept(pc, message)) connection.RequestDisconnect();
                }
                foreach (var message in Netcode.RPC.Query<TrackLoadedMessage>(connection))
                {
                    if (message.Race != raceNumber || !racing.Contains(pc)) continue;
                    onTrack.Add(pc);
                    // Otherwise it would get the Vehicles of the last Race, which are still here.
                    if (raceShown == raceNumber) connection.EnableGhostReplication(true);
                }
            }
            if (isServer) LetIn();
            beacon?.Answer(new OpenGame(Environment.MachineName, "", port, lobby.Players.Count, racing.Count > 0));
            if (Time.realtimeSinceStartup >= newsAt) TellNews();
        }

        /// <returns>False if it is a new PC and there is no room for its Players.</returns>
        bool TryAccept(int pc, PlayersMessage message)
        {
            if (!lobby.TrySettle(pc, message.Players.ToPlayers()))
            {
                if (!answered.ContainsKey(pc)) return false;
                // Nobody plays there for the moment, or somebody else was faster in taking the place.
                lobby.Leave(pc);
            }
            answered[pc] = message.Number;
            Recognise(pc, message.IdOfPC.ToString());
            return true;
        }

        /// <summary>Whoever is not in the lobby only stays for a while.</summary>
        void Guard(Connection connection)
        {
            var pc = connection.NetworkId.Value;
            if (!outsideUntil.TryGetValue(pc, out var until)) outsideUntil[pc] = Time.realtimeSinceStartup + LongestStayOutside;
            else if (Time.realtimeSinceStartup <= until) return;
            // Others have tried so many wrong ones that its own was not even looked at.
            else if (waiting.ContainsKey(pc)) Refuse(connection, NetworkGameEnd.TooManyMistakes);
            else connection.RequestDisconnect();
        }

        /// <summary>It gets a moment to learn why before it has to go.</summary>
        void Refuse(Connection connection, NetworkGameEnd reason)
        {
            var pc = connection.NetworkId.Value;
            waiting.Remove(pc);
            outsideUntil[pc] = Time.realtimeSinceStartup + SecondsToReadRefusal;
            Netcode.RPC.Invoke(new RefusalMessage { Reason = reason }, connection);
            GameServer.Report($"PC {pc} was refused: {reason}");
        }

        /// <summary>Lets in those who know the Join Code, as long as there is room.</summary>
        void LetIn()
        {
            foreach (var connection in Netcode.AllConnections)
            {
                var pc = connection.NetworkId.Value;
                if (!waiting.TryGetValue(pc, out var message)) continue;
                if (idOfServerGame != "" && message.Game != idOfServerGame)
                {
                    Refuse(connection, NetworkGameEnd.GameEnded);
                    continue;
                }
                if (check.IsRight(message.JoinCode.ToString(), Time.realtimeSinceStartup) is not { } isRight) return;
                if (isRight && TryAccept(pc, message))
                {
                    waiting.Remove(pc);
                    outsideUntil.Remove(pc);
                    GameServer.Report($"PC {pc} has joined");
                    continue;
                }
                Refuse(connection, isRight ? NetworkGameEnd.NoRoom : NetworkGameEnd.WrongJoinCode);
            }
        }

        /// <summary>Does on the Server what the Leader wants.</summary>
        void FollowLeader()
        {
            foreach (var connection in Netcode.AllConnections)
                foreach (var message in Netcode.RPC.Query<LeadMessage>(connection))
                    if (connection.NetworkId.Value == LeadingPC) Follow(message);
            // It may be faster than the Server in coming back to the lobby.
            if (!isRaceWanted || IsTravelling) return;
            isRaceWanted = false;
            if (!IsRaceRunning)
            {
                if (lobby.Players.All(player => player.IsReady)) StartRaceForAll(CanGoOnWithCup ? interruptedCup : RaceSetup.NewCup(options, Tracks, Arenas));
            }
            else if (FindAnyObjectByType<Contest>() is { } race && race.Clock.Phase == RacePhase.Over) StartRaceForAll(RaceSetup.CountRace(race));
        }

        /// <summary>Whether somebody has returned who took part in a Cup that ended because everybody had lost the connection.</summary>
        bool CanGoOnWithCup => options.IsCup && interruptedCup != null && interruptedCup.Venues.SequenceEqual(options.Contest == ContestKind.Derby ? Arenas : Tracks) && idsOfPCs.Values.Any(cupPCs.Contains);

        void Follow(LeadMessage message)
        {
            if (!IsRaceRunning && message.Options.IsPossible(Tracks, Arenas)) options = message.Options.ToOptions();
            if (message.Wish == LeaderWish.StartRace) isRaceWanted = true;
            if (message.Wish == LeaderWish.EndRace && IsRaceRunning) EndRaceForAll();
        }

        /// <summary>
        /// Whoever returns may still seem to be here from before. The one that came last gets the id then, and with it
        /// the points in the Cup.
        /// </summary>
        void Recognise(int pc, string idOfPC)
        {
            // The Host was never gone, so this is a second game on the same PC.
            if (!isServer && idOfPC == idsOfPCs[Here]) idOfPC += $" {pc}";
            foreach (var other in idsOfPCs.Where(other => other.Key != pc && other.Value == idOfPC).Select(other => other.Key).ToArray())
                idsOfPCs[other] = $"{idOfPC} {other}";
            idsOfPCs[pc] = idOfPC;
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
                    Leader = LeadingPC,
                    Players = players.ToMessage(),
                    Options = SentOptions.Of(options, NextVenue),
                    Stage = cup?.Stage,
                    IsRaceRunning = racing.Count > 0,
                    Weather = weather,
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
            foreach (var refusal in Netcode.RPC.Query<RefusalMessage>()) endOnNextUpdate = refusal.Reason;
            foreach (var message in Netcode.RPC.Query<LobbyMessage>())
            {
                var (isNew, wasLeader) = (!isAdmitted, IsLeader);
                news = message;
                isAdmitted = true;
                players = message.Players.ToPlayers();
                if (isNew && joinCode != "") GameOptions.RememberJoinCode(gameId, joinCode);
                // Whoever leads knows better than the Server, which only hears of it later.
                if (wasLeader && IsLeader) continue;
                if (isNew && IsLeader && ownOptions != null)
                {
                    options = ownOptions;
                    continue;
                }
                options = message.Options.ToOptions();
            }
        }

        void OnConnectionEvent(Connection connection, NetcodeConnectionEvent change)
        {
            if (!isRunning || change.State != ConnectionState.State.Disconnected) return;
            // The worlds can't be shut down from within their own event.
            if (!isHost)
            {
                endOnNextUpdate = endOnNextUpdate ?? Disconnection.Explain(change.DisconnectReason, isAdmitted, IsOnServer);
                if (raceShown != 0) HideTrack();
            }
            else
            {
                var pc = change.Id.Value;
                if (isServer && answered.ContainsKey(pc)) GameServer.Report($"PC {pc} has left");
                lobby.Disconnect(pc);
                waiting.Remove(pc);
                outsideUntil.Remove(pc);
                answered.Remove(pc);
                lastNews.Remove(pc);
                racing.Remove(pc);
                onTrack.Remove(pc);
                idsOfPCs.Remove(pc);
                if (FindAnyObjectByType<Contest>() is { } contest) contest.Leave(pc);
                if (isServer && !IsRaceRunning && cup != null) InterruptCup();
            }
        }

        /// <summary>Nobody is left in the Race, but they may return.</summary>
        void InterruptCup()
        {
            interruptedCup = FindAnyObjectByType<Contest>() is { } race && race.Clock.Phase == RacePhase.Over ? RaceSetup.CountRace(race) : cup;
            cup = null;
        }

        IEnumerator GoToMenu()
        {
            isOnTheWay = true;
            yield return LetVehiclesGo();
            yield return SceneManager.LoadSceneAsync(RaceSetup.Menu);
            ReleaseDevices();
            told = null;
            raceShown = 0;
            isOnTheWay = false;
        }

        IEnumerator GoToTrack(int race)
        {
            // The Leader may want something else by now, but the Server has decided.
            var raceOptions = isHost ? options : news.Options.ToOptions();
            var venue = isHost ? NextVenue : raceOptions.Venue;
            var stage = isHost ? cup?.Stage : news.Stage;
            if (!Application.CanStreamedLevelBeLoaded(venue))
            {
                endOnNextUpdate = NetworkGameEnd.DifferentVersion;
                yield break;
            }
            isOnTheWay = true;
            vehiclesFollowed = 0;
            yield return LetVehiclesGo();
            RaceSetup.Current = RaceSetup.Shared(playersHere.ToArray(), raceOptions, cup, stage, isHost ? weather : news.Weather);
            yield return SceneManager.LoadSceneAsync(venue);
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
                // Those that were faster have waited for the new Vehicles.
                foreach (var connection in Netcode.AllConnections)
                {
                    var pc = connection.NetworkId.Value;
                    if (onTrack.Contains(pc) && racing.Contains(pc)) connection.EnableGhostReplication(true);
                }
            }
            else if (Netcode.LocalConnection.IsValid())
            {
                Netcode.LocalConnection.EnableGhostReplication(true);
                Netcode.RPC.Invoke(new TrackLoadedMessage { Race = race }, Netcode.LocalConnection);
            }
            raceShown = race;
            isOnTheWay = false;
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
            var race = FindAnyObjectByType<Contest>();
            things.Share();
            race.LookForObstacles();
            Instantiate(racePrefab);
            var grid = new NetworkGrid(race, vehiclePrefab, models);
            grid.Fill(lobby.Players, racing, options.Bots, cup, idsOfPCs);
        }

        /// <summary>Shows the Players here their Vehicles as they arrive, but in the same order as in the menu.</summary>
        void FollowNextVehicle()
        {
            var next = FindObjectsByType<NetworkVehicle>().FirstOrDefault(vehicle => vehicle.didStart && vehicle.IsDrivenHere && vehicle.LocalPlayer == vehiclesFollowed);
            if (!next) return;
            FindAnyObjectByType<LocalPlayers>().Follow(next.GetComponent<Vehicle>(), RaceSetup.Current.Players[vehiclesFollowed].Share);
            vehiclesFollowed++;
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
