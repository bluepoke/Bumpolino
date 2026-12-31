using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A contest over a number of laps on a Track, or a Knockout, in which the last one of every lap is out.</summary>
    // As in the base class, which Unity does not look at for this.
    [DefaultExecutionOrder(-10)]
    public sealed class Race : Contest
    {
        // Clearly past it, so that it is not passed a second time.
        const float ResetMetresPastCheckpoint = 0.1f;

        const int MetresToStartLine = 5;

        // Longer than a Vehicle, so that nobody starts beside anybody else. The next one in the same column is so far away
        // that not even the fastest reaches it during a Start Boost.
        const int MetresBetweenStartPlaces = 5;

        // m to the right of the middle of the road, from the front to the back and over again.
        static readonly float[] StartColumns = { -3.4f, 0f, 3.4f };

        // m to the right of the middle of the road. As many as Players on one PC, who might get into trouble together.
        static readonly float[] ResetLanes = { -1.3f, 1.3f, -3.9f, 3.9f };

        [SerializeField] Track track;
        [SerializeField, Min(1)] int laps = 5;
        [SerializeField, Tooltip("Vehicles use up fuel and have to refuel in the Pit Lane")] bool hasRefuelling = true;

        public RaceConfiguration Configuration => new RaceConfiguration(Laps, track.Checkpoints.Count, track.Length, HasRefuelling);

        /// <summary>Whether it is a Knockout. To be settled before the start.</summary>
        public bool IsKnockout { get; set; }

        public override ContestKind Kind => IsKnockout ? ContestKind.Knockout : ContestKind.Race;

        /// <summary>To be settled before the start. In a Knockout it depends on how many Vehicles there are.</summary>
        public int Laps { get => IsKnockout ? KnockoutRules.LapsFor(Entries.Count) : laps; set => laps = value; }

        /// <summary>Whether Vehicles use up fuel. To be settled before the start. Never in a Knockout.</summary>
        public bool HasRefuelling { get => hasRefuelling && !IsKnockout; set => hasRefuelling = value; }

        /// <summary>Who is out of a Knockout if nothing changes until the others have finished the lap. None before the middle of it.</summary>
        public Vehicle LastOne => IsKnockout && Clock.IsRunning && KnockoutRules.LastOne(Standings.Select(ProgressOf).ToArray(), Configuration) is { } last ? Standings[last] : null;

        /// <summary>The lap after which a Vehicle was out of a Knockout.</summary>
        public int LapOfGoingOut(Vehicle vehicle) => KnockoutRules.LapOfGoingOut(Entries.Count, ProgressOf(vehicle).OutAtPosition);

        public Track Track => track;

        public override Venue Venue => track;

        public override IVehicleControls NewBot(Vehicle vehicle, BotLevel level, int seed) => new Bot(vehicle, track, level, seed, this);

        /// <summary>The Checkpoint that a Vehicle must not miss, and has to go back to if it did. The one before it may be left out. Null once it has finished.</summary>
        public int? DueCheckpointOf(Vehicle vehicle) =>
            ProgressOf(vehicle) is { HasFinished: false } progress ? progress.DueCheckpoint(Configuration) : (int?)null;

        /// <summary>m of road that a Vehicle still has to cover up to the finish. 0 once it is there.</summary>
        public float MetresToFinish(Vehicle vehicle)
        {
            var entry = EntryOf(vehicle);
            if (entry.Progress.HasFinished) return 0f;
            var checkpoints = Laps * track.Checkpoints.Count + 1 - entry.Progress.CheckpointsPassed;
            return checkpoints * track.Length / track.Checkpoints.Count - entry.MetresGained(track, Configuration);
        }

        /// <summary>How far a Vehicle gets with what is in its tank. Any distance without refuelling.</summary>
        public float MetresOfFuel(Vehicle vehicle) => HasRefuelling ? ProgressOf(vehicle).Fuel * Configuration.MetresPerTank : float.PositiveInfinity;

        /// <summary>The Refuelling Bays that Bots are on the way to or stand in, so that no two go for the same one.</summary>
        internal Dictionary<int, RefuellingPlan> ClaimedBays { get; } = new Dictionary<int, RefuellingPlan>();

        private protected override RaceClock NextClock(RaceFacts facts, float deltaTime) => RaceRules.StepClock(Clock, facts, deltaTime);

        private protected override RaceEvents StepEntry(RaceEntry entry, float deltaTime)
        {
            var events = entry.Step(Configuration, Clock, Finished, deltaTime);
            if (!IsKnockout || (events & (RaceEvents.LapStarted | RaceEvents.Finished)) == 0) return events;
            ThrowOutLast();
            // Whoever is out stays where they are.
            return entry.Progress.IsOut ? events & ~RaceEvents.Reset : events;
        }

        /// <summary>Only Players get a Balloon, and only as long as they are still there. Whoever is out at the very end needs none any more, and the others do nothing then.</summary>
        private protected override void Watch(float deltaTime)
        {
            if (!IsKnockout) return;
            if (Clock.Phase == RacePhase.Over && Entries.Count(entry => !entry.Progress.IsOut) > 1) EndLastChance();
            foreach (var entry in Entries)
            {
                if (!entry.Progress.IsOut || entry.PlayerNumber == null) continue;
                var balloon = entry.Vehicle.GetComponent<Balloon>();
                if (entry.HasLeft)
                {
                    balloon.Accept(default);
                    continue;
                }
                if (!Clock.IsRunning && !balloon.IsThere) continue;
                var hits = balloon.Step(Clock.IsRunning);
                if (Clock.IsRunning) entry.Counts.DriversHit += hits;
            }
        }

        void ThrowOutLast() => TakeOver(KnockoutRules.ThrowOutLast(HowFar(), Configuration, (float)SecondsSinceGreen));

        /// <summary>The first one was so far ahead that the others could not finish their laps in time.</summary>
        void EndLastChance()
        {
            TakeOver(KnockoutRules.ThrowOutAllButFirst(HowFar(), (float)SecondsSinceGreen));
            UpdateStandings();
        }

        /// <param name="now">How far each of the entries has got.</param>
        void TakeOver(IReadOnlyList<RaceProgress> now)
        {
            for (var i = 0; i < now.Count; i++)
                if (now[i].IsOut && !Entries[i].Progress.IsOut) Entries[i].Accept(now[i], Clock);
        }

        private protected override IReadOnlyList<int> Order() => RaceRules.Order(HowFar());

        (RaceProgress, float)[] HowFar() => Entries.Select(entry => (entry.Progress, entry.MetresGained(track, Configuration))).ToArray();

        private protected override IEnumerable<Pose> ResetPoses(RaceEntry entry)
        {
            var checkpoint = track.Checkpoints[entry.Progress.LastCheckpoint(Configuration)];
            var middle = checkpoint.Position + checkpoint.Forward * ResetMetresPastCheckpoint + checkpoint.Up * RideHeight;
            return ResetLanes.Select(metres => new Pose(middle + checkpoint.Right * metres, Quaternion.LookRotation(checkpoint.Forward, checkpoint.Up)));
        }

        /// <summary>Counted from 0 at the front. In a straight line behind the others of its column, even where the road still bends.</summary>
        private protected override Pose StartPose(int number)
        {
            var behind = MetresToStartLine + number * MetresBetweenStartPlaces;
            var place = track.CentreLine[0] - track.ForwardAt(0) * behind + track.RightAt(0) * StartColumns[number % StartColumns.Length];
            var point = track.NearestPoint(place, track.CentreLine.Count - behind);
            place = track.PointBeside(point, track.LaneOf(place, point)) + Vector3.up * RideHeight;
            return new Pose(place, Quaternion.LookRotation(track.ForwardAt(0), track.UpAt(point)));
        }

        /// <summary>The Checkpoints from its place to the start line lie ahead, and one right beside it as well.</summary>
        private protected override void PrepareForStart(RaceEntry entry)
        {
            var point = track.NearestPoint(entry.Place);
            entry.StartBehind(Enumerable.Range(1, track.Checkpoints.Count - 1).Count(checkpoint => track.PointOf(checkpoint) >= point));
        }
    }
}
