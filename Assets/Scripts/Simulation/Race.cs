using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Watches the Vehicles on the Track and lets the race rules decide what counts.</summary>
    // Before the Vehicles, so that no forces are left over that would push one away after its Reset.
    [DefaultExecutionOrder(-10)]
    public sealed class Race : MonoBehaviour
    {
        const float RideHeight = 0.75f;

        // Clearly past it, so that it is not passed a second time.
        const float ResetMetresPastCheckpoint = 0.1f;

        const int StartPlaces = 8;
        const int MetresToStartLine = 5;
        const int MetresBetweenStartRows = 5;
        const float MetresBetweenStartColumns = 4.4f;

        // Enough for a Driver who comes along to notice a Vehicle that appears.
        const float SecondsToReact = 1.5f;

        // Less than the start places are apart, so that they are filled from the front.
        const float RoomForVehicle = 4.2f;

        // m to the right of the middle of the road. As many as Players on one PC, who might get into trouble together.
        static readonly float[] ResetLanes = { -1.3f, 1.3f, -3.9f, 3.9f };

        [SerializeField] Track track;
        [SerializeField, Min(1)] int laps = 5;
        [SerializeField, Tooltip("Vehicles use up fuel and have to refuel in the Pit Lane")] bool hasRefuelling = true;
        [SerializeField, Tooltip("Sets off when the light turns green")] MovingObstacle movingObstacle;

        readonly List<RaceEntry> entries = new List<RaceEntry>();
        Rigidbody[] obstacles;
        bool somebodyPrepares;
        double secondsSinceGreen;

        public RaceConfiguration Configuration => ConfigurationWith(hasRefuelling);

        /// <summary>Whether Vehicles use up fuel. To be settled before the start.</summary>
        public bool HasRefuelling { get => hasRefuelling; set => hasRefuelling = value; }

        /// <summary>From the first Player who joins to the end of the Race.</summary>
        public RaceClock Clock { get; private set; }

        public Track Track => track;

        /// <summary>Whether there is a start place left.</summary>
        public bool HasRoom => entries.Count < StartPlaces;

        /// <summary>Whether a Vehicle can enter and it still makes sense.</summary>
        public bool IsOpen => HasRoom && Clock.Phase <= RacePhase.Underway;

        /// <summary>All Vehicles, from the first to the last. In the order of entering until the light is green, and fixed once the Race is over.</summary>
        public IReadOnlyList<Vehicle> Standings { get; private set; } = new Vehicle[0];

        /// <summary>A Vehicle takes part now. Its place counts up from 0.</summary>
        public event Action<Vehicle, int> Entered;

        void Awake() => obstacles = FindObjectsByType<Obstacle>().Select(obstacle => obstacle.GetComponent<Rigidbody>()).ToArray();

        /// <summary>How far a Vehicle has got.</summary>
        public RaceProgress ProgressOf(Vehicle vehicle) => entries.First(entry => entry.Vehicle == vehicle).Progress;

        /// <summary>The Checkpoint that a Vehicle has to pass next. Null once it has finished.</summary>
        public int? NextCheckpointOf(Vehicle vehicle) =>
            ProgressOf(vehicle) is { HasFinished: false } progress ? progress.NextCheckpoint(Configuration) : (int?)null;

        /// <summary>1 for the first one in the standings.</summary>
        public int PositionOf(Vehicle vehicle) => Standings.TakeWhile(other => other != vehicle).Count() + 1;

        /// <summary>Lets a Vehicle take part from the first lap on and places it behind the start line.</summary>
        /// <param name="usesFuel">False if it never has to refuel, whatever the others have to do.</param>
        public void Enter(Vehicle vehicle, bool usesFuel = true)
        {
            var entry = new RaceEntry(vehicle, usesFuel);
            var place = PlaceWithMostRoom(Enumerable.Range(0, StartPlaces).Select(StartPlace), entry);
            var point = track.NearestPoint(place);
            entry.PlaceAt(place, track.ForwardAt(point), track.UpAt(point));
            entries.Add(entry);
            somebodyPrepares = true;
            Standings = Standings.Append(vehicle).ToArray();
            Entered?.Invoke(vehicle, entries.Count - 1);
        }

        /// <summary>Exchanges a Vehicle for one of another model. Gives everybody some more time before the lights begin.</summary>
        /// <returns>False if it is too late for that.</returns>
        public bool Choose(Vehicle vehicle, VehicleModel model)
        {
            if (Clock.Phase != RacePhase.Gathering) return false;
            vehicle.Model = model;
            somebodyPrepares = true;
            return true;
        }

        /// <summary>Looks at what has happened since the last step. Call it once per physics step.</summary>
        public void Step(float deltaTime)
        {
            Clock = RaceRules.StepClock(Clock, new RaceFacts { Vehicles = entries.Count, Finished = Finished, SomebodyPrepares = somebodyPrepares }, deltaTime);
            somebodyPrepares = false;
            if (Clock.IsRunning || secondsSinceGreen > 0d) secondsSinceGreen += deltaTime;
            if (movingObstacle && movingObstacle.isActiveAndEnabled) movingObstacle.DriveTo(secondsSinceGreen);
            // In the order in which they have passed something, so that a close finish is decided fairly.
            foreach (var entry in entries.OrderBy(entry => entry.Observe(track)).ToArray())
                if (entry.Step(ConfigurationWith(hasRefuelling && entry.UsesFuel), Clock, Finished, deltaTime).HasFlag(RaceEvents.Reset)) Reset(entry);
            if (Clock.IsRunning) UpdateStandings();
        }

        RaceConfiguration ConfigurationWith(bool refuelling) =>
            new RaceConfiguration(laps, track.Checkpoints.Count, track.Length, refuelling);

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

        Vector3 StartPlace(int number)
        {
            var point = track.CentreLine.Count - MetresToStartLine - number / 2 * MetresBetweenStartRows;
            return track.PointBeside(point, (number % 2 - 0.5f) * MetresBetweenStartColumns) + Vector3.up * RideHeight;
        }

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
            return Vector3.Distance(body.position + way * share, place);
        }
    }
}
