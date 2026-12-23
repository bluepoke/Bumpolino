using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Watches the Vehicles on the Track and lets the race rules decide what counts.</summary>
    public sealed class Race : MonoBehaviour
    {
        [SerializeField] Track track;
        [SerializeField, Min(1)] int laps = 5;
        [SerializeField] Vehicle vehicle;

        Vector3? lastPosition;

        public RaceConfiguration Configuration => new RaceConfiguration(laps, track.Checkpoints.Count);

        /// <summary>How far the Vehicle of the Player has got.</summary>
        public RaceProgress Progress { get; private set; }

        /// <summary>Looks at what has happened since the last step. Call it once per physics step.</summary>
        public void Step()
        {
            var position = vehicle.GetComponent<Rigidbody>().position;
            var facts = FactsOfMoving(lastPosition ?? position, position);
            lastPosition = position;
            Progress = RaceRules.Step(Configuration, Progress, facts).progress;
        }

        void FixedUpdate() => Step();

        StepFacts FactsOfMoving(Vector3 from, Vector3 to)
        {
            for (var i = 0; i < track.Checkpoints.Count; i++)
                if (track.Checkpoints[i].IsPassed(from, to, out var backwards))
                    return new StepFacts { PassedCheckpoint = i, Backwards = backwards };
            return default;
        }
    }
}
