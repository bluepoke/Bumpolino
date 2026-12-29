using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Watches the Vehicles on the Track and lets the race rules decide what counts. In a network game only the Host
    /// does so, and the other PCs follow.
    /// </summary>
    // Before the Vehicles, so that no forces are left over that would push one away after its Reset.
    [DefaultExecutionOrder(-10)]
    public sealed class Race : MonoBehaviour
    {
        const float RideHeight = 0.75f;

        // Clearly past it, so that it is not passed a second time.
        const float ResetMetresPastCheckpoint = 0.1f;

        /// <summary>As many Vehicles can take part.</summary>
        public const int StartPlaces = 8;

        const int MetresToStartLine = 5;

        // Longer than a Vehicle, so that nobody starts beside anybody else. The next one in the same column is so far away
        // that not even the fastest reaches it during a Start Boost.
        const int MetresBetweenStartPlaces = 5;

        // m to the right of the middle of the road, from the front to the back and over again.
        static readonly float[] StartColumns = { -3.4f, 0f, 3.4f };

        // Enough for a Driver who comes along to notice a Vehicle that appears.
        const float SecondsToReact = 1.5f;

        // Less than the start places are apart, so that they are filled from the front.
        const float RoomForVehicle = 4.2f;

        // m to the right of the middle of the road. As many as Players on one PC, who might get into trouble together.
        static readonly float[] ResetLanes = { -1.3f, 1.3f, -3.9f, 3.9f };

        [SerializeField] Track track;
        [SerializeField, Min(1)] int laps = 5;
        [SerializeField, Tooltip("Vehicles use up fuel and have to refuel in the Pit Lane")] bool hasRefuelling = true;
        [SerializeField, Tooltip("Set off when the light turns green")] MovingObstacle[] movingObstacles = { };

        readonly List<RaceEntry> entries = new List<RaceEntry>();
        Rigidbody[] obstacles;
        bool somebodyEntered;
        bool hasGivenAwards;

        public RaceConfiguration Configuration => new RaceConfiguration(laps, track.Checkpoints.Count, track.Length, hasRefuelling);

        /// <summary>To be settled before the start.</summary>
        public int Laps { get => laps; set => laps = value; }

        /// <summary>Whether Vehicles use up fuel. To be settled before the start.</summary>
        public bool HasRefuelling { get => hasRefuelling; set => hasRefuelling = value; }

        /// <summary>From the first Vehicle that enters to the end of the Race.</summary>
        public RaceClock Clock { get; private set; }

        /// <summary>0 until then. Goes on after the end of the Race.</summary>
        public double SecondsSinceGreen { get; private set; }

        public Track Track => track;

        /// <summary>Whether there is a start place left.</summary>
        public bool HasRoom => entries.Count < StartPlaces;

        /// <summary>All Vehicles, from the first to the last. In the order of entering until the light is green, and fixed once the Race is over.</summary>
        public IReadOnlyList<Vehicle> Standings { get; private set; } = new Vehicle[0];

        /// <summary>A Vehicle takes part now, with the Player Marker of this number.</summary>
        public event Action<Vehicle, int> Entered;

        void Awake() => LookForObstacles();

        /// <summary>Takes note of all Obstacles that are there now. Nobody is placed where one of them is in the way.</summary>
        public void LookForObstacles() => obstacles = FindObjectsByType<Obstacle>().Select(obstacle => obstacle.GetComponent<Rigidbody>()).ToArray();

        /// <summary>How far a Vehicle has got.</summary>
        public RaceProgress ProgressOf(Vehicle vehicle) => EntryOf(vehicle).Progress;

        /// <summary>The number of the Player Marker that a Vehicle has got.</summary>
        public int MarkerOf(Vehicle vehicle) => EntryOf(vehicle).Marker;

        /// <summary>Counted from 1 through all Players. Null for a Bot.</summary>
        public int? PlayerNumberOf(Vehicle vehicle) => EntryOf(vehicle).PlayerNumber;

        /// <summary>The Player Name of whoever drives a Vehicle. Empty if they have none, and for a Bot.</summary>
        public string PlayerNameOf(Vehicle vehicle) => EntryOf(vehicle).PlayerName;

        /// <summary>The points that a Vehicle brings along from the Races before in a Cup.</summary>
        public int CupPointsOf(Vehicle vehicle) => EntryOf(vehicle).CupPoints;

        /// <summary>The overall standings of a Cup, in which the positions here already count.</summary>
        public IReadOnlyList<(Vehicle vehicle, int points)> CupStandings => Cup
            .Order(Standings.Select((vehicle, i) => (CupPointsOf(vehicle), i + 1)).ToArray())
            .Select(entry => (Standings[entry.racer], entry.points)).ToArray();

        /// <summary>By what a Cup recognises whoever drives a Vehicle. Null in a single Race, and on a PC that follows the Host.</summary>
        public string RacerOf(Vehicle vehicle) => EntryOf(vehicle).Racer;

        /// <summary>What has been counted for the Awards so far, in a Cup over all Races. Only known on the Host.</summary>
        public AwardCounts CountsOf(Vehicle vehicle) => EntryOf(vehicle).Counts;

        /// <summary>What a Player gets at the end, in a Cup for all Races so far. Null until the Race is over, and for a Bot.</summary>
        public GivenAward? AwardOf(Vehicle vehicle) => EntryOf(vehicle).Award;

        RaceEntry EntryOf(Vehicle vehicle) => entries.First(entry => entry.Vehicle == vehicle);

        /// <summary>The Checkpoint that a Vehicle must not miss, and has to go back to if it did. The one before it may be left out. Null once it has finished.</summary>
        public int? DueCheckpointOf(Vehicle vehicle) =>
            ProgressOf(vehicle) is { HasFinished: false } progress ? progress.DueCheckpoint(Configuration) : (int?)null;

        /// <summary>m of road that a Vehicle still has to cover up to the finish. 0 once it is there.</summary>
        public float MetresToFinish(Vehicle vehicle)
        {
            var entry = EntryOf(vehicle);
            if (entry.Progress.HasFinished) return 0f;
            var checkpoints = laps * track.Checkpoints.Count + 1 - entry.Progress.CheckpointsPassed;
            return checkpoints * track.Length / track.Checkpoints.Count - entry.MetresGained(track, Configuration);
        }

        /// <summary>How far a Vehicle gets with what is in its tank. Any distance without refuelling.</summary>
        public float MetresOfFuel(Vehicle vehicle) => hasRefuelling ? ProgressOf(vehicle).Fuel * Configuration.MetresPerTank : float.PositiveInfinity;

        /// <summary>The Refuelling Bays that Bots are on the way to or stand in, so that no two go for the same one.</summary>
        internal Dictionary<int, RefuellingPlan> ClaimedBays { get; } = new Dictionary<int, RefuellingPlan>();

        /// <summary>1 for the first one in the standings.</summary>
        public int PositionOf(Vehicle vehicle) => Standings.TakeWhile(other => other != vehicle).Count() + 1;

        /// <summary>Lets a Vehicle take part from the first lap on and places it behind the start line.</summary>
        /// <param name="marker">The number of the Player Marker that it would like. It gets the first free one if that is taken.</param>
        /// <param name="playerNumber">Counted from 1. None for a Bot.</param>
        /// <param name="entrant">Only in a Cup, which also decides where it starts.</param>
        /// <param name="playerName">Empty for a Bot, and for a Player without one.</param>
        public void Enter(Vehicle vehicle, int? marker = null, int? playerNumber = null, CupEntrant? entrant = null, string playerName = "")
        {
            var free = Enumerable.Range(0, StartPlaces).Except(entries.Select(other => other.Marker)).ToArray();
            var entry = new RaceEntry(vehicle, marker is { } wanted && free.Contains(wanted) ? wanted : free[0], playerNumber, playerName, entrant?.Racer, entrant?.Points ?? 0);
            entry.Counts = entrant?.Counts ?? default;
            var place = entrant is { } placed ? StartPlace(placed.StartPlace) : PlaceWithMostRoom(Enumerable.Range(0, StartPlaces).Select(StartPlace), entry);
            var point = track.NearestPoint(place);
            entry.PlaceAt(place, track.ForwardAt(0), track.UpAt(point));
            entry.StartBehind(CheckpointsUpToLine(point));
            Add(entry);
            CountHits(entry);
            somebodyEntered = true;
        }

        /// <summary>For the Awards, until the Race is over.</summary>
        void CountHits(RaceEntry entry)
        {
            entry.Vehicle.GetComponent<PowerUps>().Used += _ =>
            {
                if (Clock.IsRunning) entry.Counts.PowerUpsUsed++;
            };
            var bumps = entry.Vehicle.GetComponent<BumpCounter>();
            bumps.Bumped += cause =>
            {
                if (!Clock.IsRunning) return;
                entry.Counts.BumpsTaken++;
                if (cause) EntryOf(cause).Counts.BumpsCaused++;
            };
            bumps.Crashed += cause =>
            {
                if (!Clock.IsRunning) return;
                entry.Counts.Ejections++;
                entry.Counts.HardestJolt = Mathf.Max(entry.Counts.HardestJolt, entry.Vehicle.GetComponent<Ejection>().State.Jolt);
                if (cause) EntryOf(cause).Counts.CrashesCaused++;
            };
        }

        /// <summary>Takes note of a Vehicle that takes part on the Host, who has placed it already.</summary>
        /// <param name="cupPoints">Those from the Races before in a Cup.</param>
        public void Follow(Vehicle vehicle, int marker, int? playerNumber, string playerName = "", int cupPoints = 0) => Add(new RaceEntry(vehicle, marker, playerNumber, playerName, null, cupPoints));

        /// <summary>Takes over how far a Vehicle has got for the Host.</summary>
        public void Accept(Vehicle vehicle, RaceProgress progress, int position)
        {
            var entry = EntryOf(vehicle);
            entry.Accept(progress, Clock);
            if (entry.Position == position) return;
            entry.Position = position;
            Standings = entries.OrderBy(other => other.Position).Select(other => other.Vehicle).ToArray();
        }

        /// <summary>Takes over which Award the Host has given to a Player.</summary>
        public void Accept(Vehicle vehicle, GivenAward award) => EntryOf(vehicle).Award = award;

        /// <summary>
        /// Takes over the clock of the Host from one step ago and goes on from there, so that nobody notices the way
        /// that the green light has to travel. Only the Host knows who finishes.
        /// </summary>
        public void Accept(RaceClock clock, double secondsSinceGreen, float deltaTime)
        {
            Clock = clock;
            SecondsSinceGreen = secondsSinceGreen;
            StepClock(new RaceFacts { Vehicles = 1 }, deltaTime);
        }

        void Add(RaceEntry entry)
        {
            entries.Add(entry);
            Standings = Standings.Append(entry.Vehicle).ToArray();
            Entered?.Invoke(entry.Vehicle, entry.Marker);
        }

        /// <summary>Looks at what has happened since the last step. Call it once per physics step.</summary>
        public void Step(float deltaTime)
        {
            StepClock(new RaceFacts { Vehicles = entries.Count, Finished = Finished, SomebodyEntered = somebodyEntered }, deltaTime);
            somebodyEntered = false;
            foreach (var moving in movingObstacles)
                if (moving && moving.isActiveAndEnabled) moving.DriveTo(SecondsSinceGreen);
            // In the order in which they have passed something, so that a close finish is decided fairly.
            foreach (var entry in entries.OrderBy(entry => entry.Observe(track)).ToArray())
                if (entry.Step(Configuration, Clock, Finished, deltaTime).HasFlag(RaceEvents.Reset)) Reset(entry);
            if (Clock.IsRunning) UpdateStandings();
            if (Clock.Phase == RacePhase.Over && !hasGivenAwards) GiveAwards();
        }

        void GiveAwards()
        {
            hasGivenAwards = true;
            // Always in the same order, which decides ties.
            var players = entries.Where(entry => entry.PlayerNumber != null).OrderBy(entry => entry.PlayerNumber).ToArray();
            var given = AwardRules.Give(players.Select(entry => entry.Counts).ToArray());
            for (var i = 0; i < players.Length; i++) players[i].Award = given[i];
        }

        /// <summary>Turns the light green at once for all who have entered.</summary>
        public void SkipStart() => Clock = new RaceClock { Phase = RacePhase.Underway };

        void StepClock(RaceFacts facts, float deltaTime)
        {
            Clock = RaceRules.StepClock(Clock, facts, deltaTime);
            if (Clock.IsRunning || SecondsSinceGreen > 0d) SecondsSinceGreen += deltaTime;
        }

        int Finished => entries.Count(entry => entry.Progress.HasFinished);

        void UpdateStandings() => Standings = RaceRules
            .Order(entries.Select(entry => (entry.Progress, entry.MetresGained(track, Configuration))).ToArray())
            .Select(i => entries[i].Vehicle).ToArray();

        void FixedUpdate() => Step(Time.fixedDeltaTime);

        void Reset(RaceEntry entry)
        {
            var checkpoint = track.Checkpoints[entry.Progress.LastCheckpoint(Configuration)];
            var middle = checkpoint.Position + checkpoint.Forward * ResetMetresPastCheckpoint + checkpoint.Up * RideHeight;
            entry.PlaceAt(PlaceWithMostRoom(ResetLanes.Select(metres => middle + checkpoint.Right * metres), entry), checkpoint.Forward, checkpoint.Up);
        }

        /// <summary>Counted from 0 at the front. In a straight line behind the others of its column, even where the road still bends.</summary>
        Vector3 StartPlace(int number)
        {
            var behind = MetresToStartLine + number * MetresBetweenStartPlaces;
            var place = track.CentreLine[0] - track.ForwardAt(0) * behind + track.RightAt(0) * StartColumns[number % StartColumns.Length];
            var point = track.NearestPoint(place, track.CentreLine.Count - behind);
            return track.PointBeside(point, track.LaneOf(place, point)) + Vector3.up * RideHeight;
        }

        /// <summary>How many Checkpoints there are between a point of the centre line and the start line. One right there is among them.</summary>
        int CheckpointsUpToLine(int point) => Enumerable.Range(1, track.Checkpoints.Count - 1).Count(checkpoint => track.PointOf(checkpoint) >= point);

        /// <summary>The first one that is free, or else the one that all other Vehicles and the Obstacles stay furthest away from.</summary>
        Vector3 PlaceWithMostRoom(IEnumerable<Vector3> places, RaceEntry entry)
        {
            var others = entries.Where(other => other != entry).Select(other => other.Body)
                .Concat(obstacles.Where(obstacle => obstacle && obstacle.gameObject.activeInHierarchy)).ToArray();
            return places.OrderByDescending(place => others.Select(other => NearestApproach(other, place)).Append(RoomForVehicle).Min()).First();
        }

        /// <summary>How close something gets to a place if it goes straight on for a while.</summary>
        static float NearestApproach(Rigidbody body, Vector3 place)
        {
            var way = body.linearVelocity * SecondsToReact;
            var share = way == Vector3.zero ? 0f : Mathf.Clamp01(Vector3.Dot(place - body.position, way) / way.sqrMagnitude);
            return Vector3.Distance(body.position + way * share, place) - MovingObstacle.ReachBeyondVehicle(body);
        }
    }
}
