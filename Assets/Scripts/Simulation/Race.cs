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
        const float MetresPastCheckpoint = 0.1f;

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

        readonly List<RaceEntry> entries = new List<RaceEntry>();

        public RaceConfiguration Configuration => new RaceConfiguration(laps, track.Checkpoints.Count);

        /// <summary>A Vehicle takes part now. Its place counts up from 0.</summary>
        public event Action<Vehicle, int> Entered;

        /// <summary>How far a Vehicle has got.</summary>
        public RaceProgress ProgressOf(Vehicle vehicle) => entries.First(entry => entry.Vehicle == vehicle).Progress;

        /// <summary>Lets a Vehicle take part from the first lap on and places it behind the start line.</summary>
        public void Enter(Vehicle vehicle)
        {
            var entry = new RaceEntry(vehicle);
            var place = PlaceWithMostRoom(Enumerable.Range(0, StartPlaces).Select(StartPlace), entry);
            entry.PlaceAt(place, track.ForwardAt(track.NearestPoint(place)));
            entries.Add(entry);
            Entered?.Invoke(vehicle, entries.Count - 1);
        }

        /// <summary>Looks at what has happened since the last step. Call it once per physics step.</summary>
        public void Step(float deltaTime)
        {
            foreach (var entry in entries)
                if (entry.Step(track, Configuration, deltaTime).HasFlag(RaceEvents.Reset)) Reset(entry);
        }

        void FixedUpdate() => Step(Time.fixedDeltaTime);

        void Reset(RaceEntry entry)
        {
            var checkpoint = track.Checkpoints[entry.Progress.LastCheckpoint(Configuration)];
            var right = Vector3.Cross(Vector3.up, checkpoint.Forward).normalized;
            var middle = checkpoint.Position + checkpoint.Forward * MetresPastCheckpoint + Vector3.up * RideHeight;
            entry.PlaceAt(PlaceWithMostRoom(ResetLanes.Select(metres => middle + right * metres), entry), checkpoint.Forward);
        }

        Vector3 StartPlace(int number)
        {
            var point = track.CentreLine.Count - MetresToStartLine - number / 2 * MetresBetweenStartRows;
            return track.PointBeside(point, (number % 2 - 0.5f) * MetresBetweenStartColumns) + Vector3.up * RideHeight;
        }

        /// <summary>The first one that is free, or else the one that all other Vehicles stay furthest away from.</summary>
        Vector3 PlaceWithMostRoom(IEnumerable<Vector3> places, RaceEntry entry)
        {
            var others = entries.Where(other => other != entry).ToArray();
            return places.OrderByDescending(place => others.Select(other => other.NearestApproachTo(place, SecondsToReact)).Append(RoomForVehicle).Min()).First();
        }
    }
}
