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

        // More than the room in a tight spot, less than a Vehicle that is free covers in a moment.
        const float MetresToGetFree = 1.5f;

        [SerializeField] Track track;
        [SerializeField, Min(1)] int laps = 5;
        [SerializeField] Vehicle vehicle;

        Vector3? lastPosition;
        Vector3? placeToGetAwayFrom;

        public RaceConfiguration Configuration => new RaceConfiguration(laps, track.Checkpoints.Count);

        /// <summary>How far the Vehicle of the Player has got.</summary>
        public RaceProgress Progress { get; private set; }

        /// <summary>Looks at what has happened since the last step. Call it once per physics step.</summary>
        public void Step(float deltaTime)
        {
            var position = vehicle.GetComponent<Rigidbody>().position;
            var facts = FactsOfMoving(lastPosition ?? position, position);
            facts.Mobility = MobilityAt(position);
            lastPosition = position;

            RaceEvents events;
            (Progress, events) = RaceRules.Step(Configuration, Progress, facts, deltaTime);
            if (events.HasFlag(RaceEvents.Reset)) ResetVehicle();
        }

        void FixedUpdate() => Step(Time.fixedDeltaTime);

        void ResetVehicle()
        {
            var checkpoint = track.Checkpoints[Progress.LastCheckpoint(Configuration)];
            var place = checkpoint.Position + checkpoint.Forward * MetresPastCheckpoint + Vector3.up * RideHeight;
            vehicle.PlaceAt(place, Quaternion.LookRotation(checkpoint.Forward));
            lastPosition = place;
        }

        Mobility MobilityAt(Vector3 position)
        {
            if (vehicle.IsOverturned || track.IsFarBelowRoad(position))
            {
                placeToGetAwayFrom = null;
                return Mobility.Helpless;
            }
            if (placeToGetAwayFrom is { } place && Vector3.Distance(place, position) < MetresToGetFree)
                return vehicle.WantsToDrive ? Mobility.Helpless : Mobility.Waiting;

            placeToGetAwayFrom = position;
            return Mobility.Free;
        }

        StepFacts FactsOfMoving(Vector3 from, Vector3 to)
        {
            for (var i = 0; i < track.Checkpoints.Count; i++)
                if (track.Checkpoints[i].IsPassed(from, to, out var backwards))
                    return new StepFacts { PassedCheckpoint = i, Backwards = backwards };
            return default;
        }
    }
}
