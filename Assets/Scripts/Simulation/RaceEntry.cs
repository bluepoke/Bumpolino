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
        StepFacts facts;
        Vector3? placeToGetAwayFrom;

        public readonly Vehicle Vehicle;

        public RaceProgress Progress { get; private set; }

        public Vector3 Position => body.position;

        /// <summary>How close the Vehicle gets to a place if it goes straight on for a while.</summary>
        public float NearestApproachTo(Vector3 place, float seconds)
        {
            var way = body.linearVelocity * seconds;
            var share = way == Vector3.zero ? 0f : Mathf.Clamp01(Vector3.Dot(place - Position, way) / way.sqrMagnitude);
            return Vector3.Distance(Position + way * share, place);
        }

        public RaceEntry(Vehicle vehicle)
        {
            Vehicle = vehicle;
            body = vehicle.GetComponent<Rigidbody>();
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
