using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A contest of three minutes in an Arena in which Bumps and Crashes give points to whoever has caused them.</summary>
    // As in the base class, which Unity does not look at for this.
    [DefaultExecutionOrder(-10)]
    public sealed class Derby : Contest
    {
        [SerializeField] Arena arena;

        // There is no way that anybody could be ahead on.
        static readonly PowerUp[] OnlyOnRoads = { PowerUp.Swap };

        readonly DerbyScores scores = new DerbyScores();

        internal override IReadOnlyCollection<PowerUp> LeftOutPowerUps => OnlyOnRoads;

        public Arena Arena => arena;

        /// <summary>Until everything ends.</summary>
        public float SecondsLeft => DerbyRules.SecondsLeft(Clock);

        public override Venue Venue => arena;

        public override ContestKind Kind => ContestKind.Derby;

        public override IVehicleControls NewBot(Vehicle vehicle, BotLevel level, int seed) => new DerbyBot(vehicle, this, level, seed);

        /// <summary>What a Vehicle has achieved so far.</summary>
        public DerbyScore ScoreOf(Vehicle vehicle) => scores[NumberOf(vehicle)];

        /// <summary>Takes over what the Host has counted for a Vehicle.</summary>
        public void Accept(Vehicle vehicle, DerbyScore score) => scores[NumberOf(vehicle)] = score;

        protected override void Awake()
        {
            base.Awake();
            Entered += Watch;
        }

        void Watch(Vehicle vehicle, int marker)
        {
            var hit = scores.Count;
            scores.Enter();
            var bumps = vehicle.GetComponent<BumpCounter>();
            bumps.Bumped += cause => Count(cause, scores.CountBump);
            bumps.Crashed += cause => Count(cause, scores.CountCrash);

            // At once, because the last one may come just before the end. Nobody gets anything for a Crash that nobody has caused.
            void Count(Vehicle cause, System.Action<int, int, float> points)
            {
                if (!Clock.IsRunning || !cause) return;
                points(NumberOf(cause), hit, Clock.SecondsInPhase);
                UpdateStandings();
            }
        }

        int NumberOf(Vehicle vehicle) => Entries.TakeWhile(entry => entry.Vehicle != vehicle).Count();

        private protected override Pose StartPose(int number) => OnWheels(arena.StartPose(number));

        private protected override IEnumerable<Pose> ResetPoses(RaceEntry entry) => arena.ResetPoses(entry.Place).Select(OnWheels);

        static Pose OnWheels(Pose ground) => new Pose(ground.position + ground.up * RideHeight, ground.rotation);

        private protected override RaceClock NextClock(RaceFacts facts, float deltaTime) => DerbyRules.StepClock(Clock, facts, deltaTime);

        // There are no laps and there is no fuel to count, but the Start Boost and the Reset are those of a Race.
        private protected override RaceEvents StepEntry(RaceEntry entry, float deltaTime) => entry.Step(default, Clock, 0, deltaTime);

        // At the beginning nobody is better than the others.
        private protected override bool IsInContention(Vehicle vehicle) => ScoreOf(vehicle).Points > 0;

        private protected override IReadOnlyList<int> Order() => scores.Order();
    }
}
