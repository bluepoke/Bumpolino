using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// What a Race and a Derby have in common: watches the Vehicles that take part, from the traffic lights to the end, and
    /// lets the rules decide what counts. In a network game only the Host does so, and the other PCs follow.
    /// </summary>
    // Before the Vehicles, so that no forces are left over that would push one away after its Reset.
    [DefaultExecutionOrder(-10)]
    public abstract class Contest : MonoBehaviour
    {
        /// <summary>m from the ground to the middle of a Vehicle at rest.</summary>
        internal const float RideHeight = 0.75f;

        /// <summary>As many Vehicles can take part at the most, whatever the way to play.</summary>
        public const int StartPlaces = 8;

        // Enough for a Driver who comes along to notice a Vehicle that appears.
        const float SecondsToReact = 1.5f;

        // Less than the start places are apart, so that they are filled from the front.
        const float RoomForVehicle = 4.2f;

        // m from one Vehicle to the other.
        const float ReachOfSwap = 40f;

        [SerializeField, Tooltip("Set off when the light turns green")] TimedObstacle[] movingObstacles = { };

        readonly List<RaceEntry> entries = new List<RaceEntry>();
        Rigidbody[] obstacles;
        bool somebodyEntered;
        bool hasGivenAwards;

        /// <summary>From the first Vehicle that enters to the end.</summary>
        public RaceClock Clock { get; private set; }

        /// <summary>0 until then. Goes on after the end.</summary>
        public double SecondsSinceGreen { get; private set; }

        /// <summary>As many Vehicles can take part in this contest.</summary>
        private protected virtual int Places => StartPlaces;

        /// <summary>Whether there is a start place left.</summary>
        public bool HasRoom => entries.Count < Places;

        /// <summary>All Vehicles, from the first to the last. In the order of entering until the light is green, and fixed once it is over.</summary>
        public IReadOnlyList<Vehicle> Standings { get; private set; } = new Vehicle[0];

        /// <summary>Those in the standings who are not out of a Knockout. All of them in any other contest.</summary>
        public IEnumerable<Vehicle> StillIn => Standings.Where(vehicle => !vehicle.IsOut);

        /// <summary>Whoever is first among those who are still under way. None before the green light.</summary>
        internal Vehicle First => Clock.IsRunning ? Standings.FirstOrDefault(IsInContention) : null;

        /// <summary>The Power-Ups that are never in a crate here, because they make no sense in this kind of contest.</summary>
        internal virtual IReadOnlyCollection<PowerUp> LeftOutPowerUps => Array.Empty<PowerUp>();

        /// <summary>How much somebody needs a good Power-Up, from 0 for the first one to 1 for the last one. In between if they are alone.</summary>
        internal virtual float NeedOfHelp(Vehicle vehicle)
        {
            var vehicles = StillIn.Count();
            return vehicles < 2 ? 0.5f : Mathf.Clamp01((PositionOf(vehicle) - 1f) / (vehicles - 1f));
        }

        /// <summary>A Vehicle takes part now, with the Player Marker of this number.</summary>
        public event Action<Vehicle, int> Entered;

        /// <summary>In the order of entering.</summary>
        private protected IReadOnlyList<RaceEntry> Entries => entries;

        private protected int Finished => entries.Count(entry => entry.Progress.HasFinished && !entry.Progress.IsOut);

        /// <summary>The way to play.</summary>
        public abstract ContestKind Kind { get; }

        /// <summary>The Track or the Arena.</summary>
        public abstract Venue Venue { get; }

        /// <summary>Where a Vehicle starts and which way it faces.</summary>
        /// <param name="number">Counted from 0.</param>
        private protected abstract Pose StartPose(int number);

        /// <summary>Settles how far a Vehicle has got that was just placed at the start.</summary>
        private protected virtual void PrepareForStart(RaceEntry entry) { }

        /// <summary>Where a Reset may place a Vehicle, the best one first.</summary>
        private protected abstract IEnumerable<Pose> ResetPoses(RaceEntry entry);

        private protected abstract RaceClock NextClock(RaceFacts facts, float deltaTime);

        private protected abstract RaceEvents StepEntry(RaceEntry entry, float deltaTime);

        /// <summary>Looks at what the Host has to decide in every step apart from the Vehicles, right after the clock has moved on.</summary>
        private protected virtual void Watch(float deltaTime) { }

        /// <summary>Which of the entries is first, second and so on. Counts through them from 0.</summary>
        private protected abstract IReadOnlyList<int> Order();

        /// <summary>Whether a Vehicle can count as the first one.</summary>
        private protected virtual bool IsInContention(Vehicle vehicle) => !ProgressOf(vehicle).HasFinished;

        /// <summary>Somebody who drives a Vehicle here with the same input as a Player.</summary>
        /// <param name="seed">Makes Bots of the same level differ a little.</param>
        public abstract IVehicleControls NewBot(Vehicle vehicle, BotLevel level, int seed);

        protected virtual void Awake() => LookForObstacles();

        /// <summary>Takes note of all Obstacles that are there now. Nobody is placed where one of them is in the way.</summary>
        public void LookForObstacles()
        {
            obstacles = FindObjectsByType<Obstacle>().Select(obstacle => obstacle.GetComponent<Rigidbody>()).ToArray();
            TimedObstacles = obstacles.Select(obstacle => obstacle.GetComponent<TimedObstacle>()).Where(timed => timed).ToArray();
        }

        /// <summary>The Obstacles that move by themselves.</summary>
        internal IReadOnlyList<TimedObstacle> TimedObstacles { get; private set; } = new TimedObstacle[0];

        /// <summary>How far a Vehicle has got.</summary>
        public RaceProgress ProgressOf(Vehicle vehicle) => EntryOf(vehicle).Progress;

        /// <summary>The number of the Player Marker that a Vehicle has got.</summary>
        public int MarkerOf(Vehicle vehicle) => EntryOf(vehicle).Marker;

        /// <summary>The one with the Player Marker of this number. None if there is no such Vehicle.</summary>
        internal Vehicle VehicleWith(int marker) => entries.Find(entry => entry.Marker == marker)?.Vehicle;

        /// <summary>Whether Players on the same PC drive both of them. Only known on the Host.</summary>
        internal bool AreAtSamePC(Vehicle one, Vehicle other) =>
            EntryOf(one) is { PlayerNumber: not null, PC: var pc } && EntryOf(other) is { PlayerNumber: not null } second && second.PC == pc;

        /// <summary>Counted from 1 through all Players. Null for a Bot.</summary>
        public int? PlayerNumberOf(Vehicle vehicle) => EntryOf(vehicle).PlayerNumber;

        /// <summary>The Player Name of whoever drives a Vehicle. Empty if they have none, and for a Bot.</summary>
        public string PlayerNameOf(Vehicle vehicle) => EntryOf(vehicle).PlayerName;

        /// <summary>The points that a Vehicle brings along from before in a Cup.</summary>
        public int CupPointsOf(Vehicle vehicle) => EntryOf(vehicle).CupPoints;

        /// <summary>The overall standings of a Cup, in which the positions here already count.</summary>
        public IReadOnlyList<(Vehicle vehicle, int points)> CupStandings => Cup
            .Order(Standings.Select((vehicle, i) => (CupPointsOf(vehicle), i + 1)).ToArray())
            .Select(entry => (Standings[entry.racer], entry.points)).ToArray();

        /// <summary>By what a Cup recognises whoever drives a Vehicle. Null without one, and on a PC that follows the Host.</summary>
        public string RacerOf(Vehicle vehicle) => EntryOf(vehicle).Racer;

        /// <summary>What has been counted for the Awards so far, in a Cup from its beginning. Only known on the Host.</summary>
        public AwardCounts CountsOf(Vehicle vehicle) => EntryOf(vehicle).Counts;

        /// <summary>What a Player gets at the end, in a Cup for everything so far. Null until it is over, and for a Bot.</summary>
        public GivenAward? AwardOf(Vehicle vehicle) => EntryOf(vehicle).Award;

        private protected RaceEntry EntryOf(Vehicle vehicle) => entries.First(entry => entry.Vehicle == vehicle);

        /// <summary>1 for the first one in the standings.</summary>
        public int PositionOf(Vehicle vehicle) => Standings.TakeWhile(other => other != vehicle).Count() + 1;

        /// <summary>Lets a Vehicle take part from the beginning and places it at the start.</summary>
        /// <param name="marker">The number of the Player Marker that it would like. It gets the first free one if that is taken.</param>
        /// <param name="playerNumber">Counted from 1. None for a Bot.</param>
        /// <param name="entrant">Only in a Cup, which also decides where it starts.</param>
        /// <param name="playerName">Empty for a Bot, and for a Player without one.</param>
        /// <param name="team">For which the Player wants to play. Only matters in Autoball.</param>
        /// <param name="pc">The number of the PC on which the Player sits. Always the same one without a network game.</param>
        public void Enter(Vehicle vehicle, int? marker = null, int? playerNumber = null, CupEntrant? entrant = null, string playerName = "", Team? team = null, int pc = 0)
        {
            var free = Enumerable.Range(0, StartPlaces).Except(entries.Select(other => other.Marker)).ToArray();
            var entry = new RaceEntry(vehicle, marker is { } wanted && free.Contains(wanted) ? wanted : free[0], playerNumber, playerName, entrant?.Racer, entrant?.Points ?? 0, pc);
            entry.Counts = entrant?.Counts ?? default;
            entry.ChosenTeam = team;
            entry.PlaceAt(entrant is { } placed ? StartPose(placed.StartPlace) : PoseWithMostRoom(Enumerable.Range(0, Places).Select(StartPose), entry));
            PrepareForStart(entry);
            Add(entry);
            CountHits(entry);
            somebodyEntered = true;
        }

        /// <summary>For the Awards, until it is over.</summary>
        void CountHits(RaceEntry entry)
        {
            entry.Vehicle.GetComponent<PowerUps>().Used += () =>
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

        /// <summary>A PC is gone and can't come back into this contest. Its Vehicles stay. Only for the Host.</summary>
        public void Leave(int pc)
        {
            foreach (var entry in entries)
                if (entry.PlayerNumber != null && entry.PC == pc) entry.HasLeft = true;
        }

        /// <summary>Takes note of a Vehicle that takes part on the Host, who has placed it already.</summary>
        /// <param name="cupPoints">Those from before in a Cup.</param>
        public void Follow(Vehicle vehicle, int marker, int? playerNumber, string playerName = "", int cupPoints = 0) => Add(new RaceEntry(vehicle, marker, playerNumber, playerName, null, cupPoints));

        /// <summary>Takes over how far a Vehicle has got for the Host.</summary>
        public void Accept(Vehicle vehicle, RaceProgress progress, int position)
        {
            var entry = EntryOf(vehicle);
            entry.Accept(progress, Clock);
            entry.ShowWhetherOut(SecondsSinceGreen);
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
            StepClock(new RaceFacts { Vehicles = entries.Count(entry => !entry.Progress.IsOut), Finished = Finished, SomebodyEntered = somebodyEntered }, deltaTime);
            somebodyEntered = false;
            Watch(deltaTime);
            foreach (var moving in movingObstacles)
                if (moving && moving.isActiveAndEnabled) moving.DriveTo(SecondsSinceGreen);
            // In the order in which they have passed something, so that a close finish is decided fairly.
            foreach (var entry in entries.OrderBy(entry => entry.Observe(Venue)).ToArray())
                if (StepEntry(entry, deltaTime).HasFlag(RaceEvents.Reset)) entry.PlaceAt(PoseWithMostRoom(ResetPoses(entry), entry));
            foreach (var entry in entries) entry.ShowWhetherOut(SecondsSinceGreen);
            if (Clock.IsRunning)
            {
                UpdateStandings();
                SwapPlaces();
            }
            if (Clock.Phase == RacePhase.Over && !hasGivenAwards) GiveAwards();
        }

        /// <summary>
        /// Lets those swap places who want to and can. Here and not in the step of a Vehicle, because all Checkpoints up to now have
        /// been counted and no forces are at work. Anybody else keeps the Swap, also if one of the two has just swapped in this step:
        /// two swaps at once would only confuse, or even cancel each other out.
        /// </summary>
        void SwapPlaces()
        {
            var swapped = new HashSet<Vehicle>();
            foreach (var entry in entries)
            {
                if (!entry.PowerUps.WantsToSwap || swapped.Contains(entry.Vehicle)) continue;
                if (OneToSwapWith(entry.Vehicle) is not { } other || swapped.Contains(other)) continue;
                entry.SwapPlacesWith(EntryOf(other));
                swapped.UnionWith(new[] { entry.Vehicle, other });
                UpdateStandings();
            }
        }

        /// <summary>
        /// The one that is one position ahead, if a Vehicle could swap places with it right now. Both need a Driver and the ground
        /// beneath them, and enough room at the place of the other. A Shield protects from it.
        /// </summary>
        internal Vehicle OneToSwapWith(Vehicle vehicle)
        {
            var position = PositionOf(vehicle);
            if (!Clock.IsRunning || position < 2 || position > Standings.Count || !CanSwap(vehicle)) return null;
            var other = Standings[position - 2];
            return CanSwap(other) && !other.GetComponent<PowerUps>().State.IsShielded && vehicle.IsWithin(ReachOfSwap, other)
                && vehicle.HasRoomAtPlaceOf(other) && other.HasRoomAtPlaceOf(vehicle) ? other : null;
        }

        bool CanSwap(Vehicle vehicle) => IsInContention(vehicle) && !vehicle.IsOut && !vehicle.IsDriverless && vehicle.CanPushOffGround;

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
            Clock = NextClock(facts, deltaTime);
            if (Clock.IsRunning || SecondsSinceGreen > 0d) SecondsSinceGreen += deltaTime;
        }

        private protected void UpdateStandings() => Standings = Order().Select(i => entries[i].Vehicle).ToArray();

        void FixedUpdate() => Step(Time.fixedDeltaTime);

        /// <summary>The first one that is free, or else the one that all other Vehicles and the Obstacles stay furthest away from.</summary>
        Pose PoseWithMostRoom(IEnumerable<Pose> poses, RaceEntry entry)
        {
            var others = entries.Where(other => other != entry && !other.Vehicle.IsOut).Select(other => other.Body)
                .Concat(obstacles.Where(obstacle => obstacle && obstacle.gameObject.activeInHierarchy)).ToArray();
            return poses.OrderByDescending(pose => others.Select(other => NearestApproach(other, pose.position)).Append(RoomForVehicle).Min()).First();
        }

        /// <summary>How close something gets to a place if it goes straight on for a while.</summary>
        static float NearestApproach(Rigidbody body, Vector3 place)
        {
            var way = body.linearVelocity * SecondsToReact;
            var share = way == Vector3.zero ? 0f : Mathf.Clamp01(Vector3.Dot(place - body.position, way) / way.sqrMagnitude);
            return Vector3.Distance(body.position + way * share, place) - TimedObstacle.ReachBeyondVehicle(body);
        }
    }
}
