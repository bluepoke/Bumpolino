using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>One Vehicle in a Race and how far it has got.</summary>
    sealed class RaceEntry
    {
        // More than the room in a tight spot, less than a Vehicle that is free covers in a moment.
        const float MetresToGetFree = 1.5f;

        Vector3 lastPosition;
        StepFacts facts;
        Vector3? placeToGetAwayFrom;

        public readonly Vehicle Vehicle;
        public readonly Rigidbody Body;

        /// <summary>Whether it has to refuel like a Player.</summary>
        public readonly bool UsesFuel;

        /// <summary>The number of its Player Marker.</summary>
        public readonly int Marker;

        public RaceProgress Progress { get; private set; }

        Vector3 Position => Body.position;

        public RaceEntry(Vehicle vehicle, bool usesFuel, int marker)
        {
            Marker = marker;
            UsesFuel = usesFuel;
            Vehicle = vehicle;
            Body = vehicle.GetComponent<Rigidbody>();
            vehicle.IsHeld = true;
        }

        /// <summary>Puts the Vehicle there without passing anything on the way.</summary>
        public void PlaceAt(Vector3 position, Vector3 forward, Vector3 up)
        {
            Vehicle.PlaceAt(position, Quaternion.LookRotation(forward, up));
            lastPosition = position;
        }

        /// <summary>Looks at what has happened since the last step.</summary>
        /// <returns>The share of the step after which the Vehicle has passed a Checkpoint, or 1.</returns>
        public float Observe(Track track)
        {
            facts = FactsOfMoving(track, lastPosition, Position, out var share);
            facts.Mobility = MobilityOn(track);
            facts.MetresDriven = Vector3.Distance(lastPosition, Position);
            facts.IsInRefuellingBay = track.IsInRefuellingBay(Position);
            facts.Accelerates = Vehicle.WantsToAccelerate;
            lastPosition = Position;
            return share;
        }

        /// <summary>Lets the race rules decide what the last observation means.</summary>
        /// <param name="finished">How many Vehicles have so far.</param>
        public RaceEvents Step(RaceConfiguration configuration, RaceClock clock, int finished, float deltaTime)
        {
            facts.AlreadyFinished = finished;
            RaceEvents events;
            (Progress, events) = RaceRules.Step(configuration, clock, Progress, facts, deltaTime);
            Vehicle.IsHeld = !clock.IsRunning;
            Vehicle.IsBoosted = Progress.SecondsLeftOfStartBoost > 0f;
            Vehicle.IsLimping = Progress.IsLimping;
            Vehicle.IsLowOnFuel = Progress.IsLowOnFuel;
            return events;
        }

        /// <summary>How far it has got since the last Checkpoint that counts. A shortcut gains nothing.</summary>
        public float MetresGained(Track track, RaceConfiguration configuration)
        {
            var checkpoint = Progress.LastCheckpoint(configuration);
            var isElsewhere = Progress.HasMissedCheckpoint && !track.IsRightAfter(checkpoint, Position);
            return isElsewhere ? 0f : track.MetresPast(checkpoint, Position);
        }

        Mobility MobilityOn(Track track)
        {
            if (Vehicle.IsOverturned || track.IsFarBelowGround(Position))
            {
                placeToGetAwayFrom = null;
                return Mobility.Helpless;
            }
            if (placeToGetAwayFrom is { } place && Vector3.Distance(place, Position) < MetresToGetFree)
                return Vehicle.WantsToDrive && !Vehicle.IsHeld ? Mobility.Helpless : Mobility.Waiting;

            placeToGetAwayFrom = Position;
            return Mobility.Free;
        }

        static StepFacts FactsOfMoving(Track track, Vector3 from, Vector3 to, out float share)
        {
            for (var i = 0; i < track.Checkpoints.Count; i++)
                if (track.Checkpoints[i].IsPassed(from, to, out var backwards, out share))
                    return new StepFacts { PassedCheckpoint = i, Backwards = backwards };
            share = 1f;
            return default;
        }
    }
}
