using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A contest of three minutes in an Arena with Goals, in which two Teams push the Ball into each other's Goal.</summary>
    // As in the base class, which Unity does not look at for this.
    [DefaultExecutionOrder(-10)]
    public sealed class Autoball : Contest
    {
        const float SecondsUntilStuck = 5f;

        // m. Nobody who stands in the middle is inside of it then.
        const float HeightToDropFrom = 4f;

        // From the middle of the Arena, as shares of its size. Two of a Team start further in front, and the third one between them before the Goal.
        static readonly Vector2[] StartPlacesOfTeam = { new Vector2(0.25f, 0.24f), new Vector2(0.25f, -0.24f), new Vector2(0.4f, 0f) };

        [SerializeField] Arena arena;

        // m/s across the field, up to which nobody has to stop the Ball.
        const float SlowestShot = 6f;

        readonly AutoballScores scores = new AutoballScores();
        readonly ShotStops stops = new ShotStops();
        readonly List<Vehicle> touching = new List<Vehicle>();
        Ball ball;
        AutoballGame game;
        Team? goal;

        // They only help against single Vehicles, but this is about the Ball.
        static readonly PowerUp[] NotForTeams = { PowerUp.Magnet, PowerUp.BeeSwarm, PowerUp.Swap };

        internal override IReadOnlyCollection<PowerUp> LeftOutPowerUps => NotForTeams;

        // The positions follow from the Teams, and also differ in a draw.
        internal override float NeedOfHelp(Vehicle vehicle) => 0.5f;

        public Arena Arena => arena;

        /// <summary>What each Bot does for its Team.</summary>
        internal AutoballRoles Roles { get; private set; }

        /// <summary>The Goals of both Teams and how much of the time is over.</summary>
        public AutoballGame Game => game;

        /// <summary>Null as long as it has not arrived on a PC that follows the Host.</summary>
        public Ball Ball
        {
            get
            {
                // In a network game another one takes the place of that in the scene.
                if (ball && ball.isActiveAndEnabled) return ball;
                if (ball) ball.Touched -= CountTouch;
                ball = FindAnyObjectByType<Ball>();
                if (ball) ball.Touched += CountTouch;
                return ball;
            }
        }

        public override Venue Venue => arena;

        public override ContestKind Kind => ContestKind.Autoball;

        private protected override int Places => TeamRules.MostVehicles;

        public override IVehicleControls NewBot(Vehicle vehicle, BotLevel level, int seed) => new AutoballBot(vehicle, this, level, seed);

        public Team TeamOf(Vehicle vehicle) => ScoreOf(vehicle).Team;

        /// <summary>For which Team a Vehicle plays and what it has achieved so far.</summary>
        public AutoballScore ScoreOf(Vehicle vehicle) => scores[NumberOf(vehicle)];

        /// <summary>The middle of the line of the Goal that a Team defends.</summary>
        public Vector3 GoalOf(Team team) => arena.MiddleOfGoal(SideOf(team));

        /// <summary>-1 on the left, 1 on the right.</summary>
        static int SideOf(Team team) => team == Team.Stripes ? -1 : 1;

        /// <summary>The Team that defends the Goal on that side.</summary>
        static Team TeamOn(float side) => side < 0f == SideOf(Team.Stripes) < 0 ? Team.Stripes : Team.Dots;

        /// <summary>The Team that scores if the Ball is in the Goal at this place.</summary>
        public Team ScoringAt(Vector3 place) => TeamRules.Other(TeamOn(place.x - arena.Middle.x));

        /// <summary>Takes over what the Host has counted for a Vehicle.</summary>
        public void Accept(Vehicle vehicle, AutoballScore score)
        {
            scores[NumberOf(vehicle)] = score;
            Hold(vehicle);
        }

        /// <summary>Takes over the Goals and the time from the Host. It goes on from there together with the clock.</summary>
        public void Accept(AutoballGame ofHost) => game = ofHost;

        protected override void Awake()
        {
            base.Awake();
            Roles = new AutoballRoles(this);
            Entered += (_, _) => scores.Enter(Entries[Entries.Count - 1].ChosenTeam);
        }

        int NumberOf(Vehicle vehicle) => Entries.TakeWhile(entry => entry.Vehicle != vehicle).Count();

        void CountTouch(Vehicle vehicle)
        {
            if (!Clock.IsRunning || game.Stage != AutoballStage.Playing || NumberOf(vehicle) >= scores.Count) return;
            scores.CountTouch(NumberOf(vehicle), game.SecondsPlayed);
            if (!touching.Contains(vehicle)) touching.Add(vehicle);
        }

        private protected override Pose StartPose(int number) => StartPose((Team)(number % 2), number / 2);

        /// <summary>In the own half, facing the middle. Both Teams start alike.</summary>
        /// <param name="number">Counted from 0 through the Team.</param>
        Pose StartPose(Team team, int number)
        {
            var share = StartPlacesOfTeam[number % StartPlacesOfTeam.Length];
            var place = arena.Middle + new Vector3(share.x * arena.Size.x, RideHeight, share.y * arena.Size.y) * SideOf(team);
            place.y = arena.Middle.y + RideHeight;
            return new Pose(place, Quaternion.LookRotation(Vector3.ProjectOnPlane(arena.Middle - place, Vector3.up)));
        }

        // Its Team is only known now.
        private protected override void PrepareForStart(RaceEntry entry)
        {
            var team = entry.ChosenTeam ?? scores.NextTeam;
            entry.PlaceAt(StartPose(team, Enumerable.Range(0, scores.Count).Count(i => scores[i].Team == team)));
        }

        private protected override IEnumerable<Pose> ResetPoses(RaceEntry entry) =>
            arena.ResetPoses(entry.Place).Select(ground => new Pose(ground.position + ground.up * RideHeight, ground.rotation));

        private protected override RaceClock NextClock(RaceFacts facts, float deltaTime)
        {
            game = AutoballRules.Step(game, Clock, goal, deltaTime);
            // At once, because this one may end the game.
            if (goal != null) UpdateStandings();
            goal = null;
            return AutoballRules.StepClock(Clock, game, facts, deltaTime);
        }

        private protected override void Watch(float deltaTime)
        {
            if (!Ball) return;
            if (game.Stage == AutoballStage.KickOff && game.SecondsInStage == 0f) KickOff();
            if (!Clock.IsRunning || game.Stage != AutoballStage.Playing) return;
            Ball.Step(deltaTime);
            CountStops(deltaTime);
            if (arena.GoalAround(Ball.Body.position, Ball.Radius) != 0)
            {
                goal = ScoringAt(Ball.Body.position);
                scores.CountGoal(goal.Value, game.SecondsPlayed);
                for (var i = 0; i < Entries.Count; i++) (Entries[i].Counts.Goals, Entries[i].Counts.OwnGoals) = (scores[i].Goals, scores[i].OwnGoals);
                stops.Forget();
            }
            else if (arena.IsLost(Ball.Body.position) || Ball.SecondsStanding >= SecondsUntilStuck)
            {
                Ball.PlaceAt(arena.Middle, HeightToDropFrom);
                stops.Forget();
            }
        }

        /// <summary>For the Awards.</summary>
        void CountStops(float deltaTime)
        {
            var stopped = stops.Step(GoalAhead(), touching.Select(vehicle => (NumberOf(vehicle), TeamOf(vehicle))).ToArray(), deltaTime);
            touching.Clear();
            if (stopped is { } number) Entries[number].Counts.ShotsStopped++;
        }

        /// <summary>The Team whose Goal the Ball is going to get into if nobody touches it. Null if it is slow or still far away.</summary>
        internal Team? GoalAhead()
        {
            var velocity = Ball.Body.linearVelocity;
            if (Mathf.Abs(velocity.x) < SlowestShot) return null;
            var team = TeamOn(velocity.x);
            var way = GoalOf(team) - Ball.Body.position;
            var seconds = Mathf.Abs(way.x / velocity.x);
            return Mathf.Abs(way.x) < arena.Size.x / 2f && Mathf.Abs(way.z - velocity.z * seconds) < arena.Goals.x / 2f ? team : (Team?)null;
        }

        /// <summary>Puts everybody and the Ball back where they were in the beginning.</summary>
        void KickOff()
        {
            Ball.PlaceAt(arena.Middle, 0f);
            touching.Clear();
            for (var i = 0; i < Entries.Count; i++)
                Entries[i].PlaceAt(StartPose(scores[i].Team, Enumerable.Range(0, i).Count(before => scores[before].Team == scores[i].Team)));
        }

        // There are no laps and there is no fuel to count, but the Start Boost and the Reset are those of a Race.
        private protected override RaceEvents StepEntry(RaceEntry entry, float deltaTime)
        {
            var events = entry.Step(default, Clock, 0, deltaTime);
            Hold(entry.Vehicle);
            return events;
        }

        /// <summary>Everybody waits for the kick-off as for the green light.</summary>
        void Hold(Vehicle vehicle) => vehicle.IsHeld |= game.Stage == AutoballStage.KickOff;

        private protected override IReadOnlyList<int> Order() => scores.Order(game);
    }
}
