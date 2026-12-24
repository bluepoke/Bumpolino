using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>One Vehicle in a Race and how far it has got.</summary>
    sealed class RaceEntry
    {
        // More than the room in a tight spot, less than a Vehicle that is free covers in a moment.
        const float MetresToGetFree = 1.5f;

        readonly Rigidbody body;
        Vector3 lastPosition;
        Vector3? placeToGetAwayFrom;

        public readonly Vehicle Vehicle;

        public RaceProgress Progress { get; private set; }

        public Vector3 Position => body.position;

        public RaceEntry(Vehicle vehicle)
        {
            Vehicle = vehicle;
            body = vehicle.GetComponent<Rigidbody>();
        }

        /// <summary>Puts the Vehicle there without passing anything on the way.</summary>
        public void PlaceAt(Vector3 position, Vector3 forward)
        {
            Vehicle.PlaceAt(position, Quaternion.LookRotation(forward));
            lastPosition = position;
        }

        /// <summary>Looks at what has happened since the last step.</summary>
        public RaceEvents Step(Track track, RaceConfiguration configuration, float deltaTime)
        {
            var facts = FactsOfMoving(track, lastPosition, Position);
            facts.Mobility = MobilityOn(track);
            lastPosition = Position;

            RaceEvents events;
            (Progress, events) = RaceRules.Step(configuration, Progress, facts, deltaTime);
            return events;
        }

        Mobility MobilityOn(Track track)
        {
            if (Vehicle.IsOverturned || track.IsFarBelowRoad(Position))
            {
                placeToGetAwayFrom = null;
                return Mobility.Helpless;
            }
            if (placeToGetAwayFrom is { } place && Vector3.Distance(place, Position) < MetresToGetFree)
                return Vehicle.WantsToDrive ? Mobility.Helpless : Mobility.Waiting;

            placeToGetAwayFrom = Position;
            return Mobility.Free;
        }

        static StepFacts FactsOfMoving(Track track, Vector3 from, Vector3 to)
        {
            for (var i = 0; i < track.Checkpoints.Count; i++)
                if (track.Checkpoints[i].IsPassed(from, to, out var backwards))
                    return new StepFacts { PassedCheckpoint = i, Backwards = backwards };
            return default;
        }
    }
}
