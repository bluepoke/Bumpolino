using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A contest over a number of laps on a Track.</summary>
    // As in the base class, which Unity does not look at for this.
    [DefaultExecutionOrder(-10)]
    public sealed class Race : Contest
    {
        // Clearly past it, so that it is not passed a second time.
        const float ResetMetresPastCheckpoint = 0.1f;

        const int MetresToStartLine = 5;
        const int MetresBetweenStartRows = 5;
        const float MetresBetweenStartColumns = 4.4f;

        // m to the right of the middle of the road. As many as Players on one PC, who might get into trouble together.
        static readonly float[] ResetLanes = { -1.3f, 1.3f, -3.9f, 3.9f };

        [SerializeField] Track track;
        [SerializeField, Min(1)] int laps = 5;
        [SerializeField, Tooltip("Vehicles use up fuel and have to refuel in the Pit Lane")] bool hasRefuelling = true;

        public RaceConfiguration Configuration => new RaceConfiguration(laps, track.Checkpoints.Count, track.Length, hasRefuelling);

        /// <summary>To be settled before the start.</summary>
        public int Laps { get => laps; set => laps = value; }

        /// <summary>Whether Vehicles use up fuel. To be settled before the start.</summary>
        public bool HasRefuelling { get => hasRefuelling; set => hasRefuelling = value; }

        public Track Track => track;

        private protected override Venue Venue => track;

        public override IVehicleControls NewBot(Vehicle vehicle, BotLevel level, int seed) => new Bot(vehicle, track, level, seed, this);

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

        private protected override RaceClock NextClock(RaceFacts facts, float deltaTime) => RaceRules.StepClock(Clock, facts, deltaTime);

        private protected override RaceEvents StepEntry(RaceEntry entry, float deltaTime) => entry.Step(Configuration, Clock, Finished, deltaTime);

        private protected override IReadOnlyList<int> Order() =>
            RaceRules.Order(Entries.Select(entry => (entry.Progress, entry.MetresGained(track, Configuration))).ToArray());

        private protected override IEnumerable<Pose> ResetPoses(RaceEntry entry)
        {
            var checkpoint = track.Checkpoints[entry.Progress.LastCheckpoint(Configuration)];
            var middle = checkpoint.Position + checkpoint.Forward * ResetMetresPastCheckpoint + checkpoint.Up * RideHeight;
            return ResetLanes.Select(metres => new Pose(middle + checkpoint.Right * metres, Quaternion.LookRotation(checkpoint.Forward, checkpoint.Up)));
        }

        private protected override Pose StartPose(int number)
        {
            var place = StartPlace(number);
            var point = track.NearestPoint(place);
            return new Pose(place, Quaternion.LookRotation(track.ForwardAt(point), track.UpAt(point)));
        }

        Vector3 StartPlace(int number)
        {
            var point = track.CentreLine.Count - MetresToStartLine - number / 2 * MetresBetweenStartRows;
            return track.PointBeside(point, (number % 2 - 0.5f) * MetresBetweenStartColumns) + Vector3.up * RideHeight;
        }
    }
}
