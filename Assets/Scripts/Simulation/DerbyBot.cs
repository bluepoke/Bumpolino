using System.Linq;
using Bumpolino.Rules;
using UnityEngine;
using Random = System.Random;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Drives a Vehicle in a Derby with the same input as a Player. Chooses somebody to hunt, turns around for them, drives
    /// around Obstacles and backs out of where it is stuck. Collects Power-Ups on the way and uses them.
    /// </summary>
    sealed class DerbyBot : IVehicleControls
    {
        const float SafeShareOfGrip = Surroundings.SafeShareOfGrip;
        const float SlowestTurn = 9f;

        // m/s that it expects to come closer at least, when it guesses where the other one will be.
        const float SlowestApproach = 10f;
        const float LongestLookAhead = 1.2f;

        // m from the edge that it aims at the most. Its nose does not touch the wall there, but whoever stands closer is still hit.
        const float RoomToEdge = 4f;

        // Whoever is that close beside or behind it can't be hit without a run-up.
        const float TooCloseToTurn = 8f;
        const float AngleToTurn = 55f;
        const float MetresOfRunUp = 14f;
        const float LongestRunUp = 1.6f;
        const float RoomToTurn = 5f;

        // m from the edge. It does not start to hunt anybody closer to it, or they would pin each other to the wall.
        const float RoomToChoose = 2.4f;

        // m between the middles. They touch, so the next hit needs a run-up too.
        const float Touching = 4.6f;

        const float ShortestHunt = 3f;
        const float LongestHunt = 7f;

        // How many metres of detour each degree is worth that it has to turn.
        const float MetresPerDegree = 0.12f;

        const float SecondsUntilGettingAway = 0.3f;
        const float SecondsUntilOtherWay = 0.35f;
        const float SecondsToGetAway = 0.8f;
        const float SlowerIsStuck = Surroundings.SlowerIsStanding;
        const float SlowerIsPushing = Surroundings.SlowerIsPushing;

        // m between the middles that it keeps from something that comes along by itself, and how it looks for a way past that.
        const float RoomToTimed = 5f;
        const float SecondsToSeeTimed = 1.8f;
        const float SecondsBetweenLooks = 0.15f;
        const float DegreesBetweenWays = 20f;
        const float FastestTurn = 140f;
        const float Braking = 18f;

        const float WidestToCrate = 50f;
        const float WidestForTurbo = 12f;
        const float ClosestForTurbo = 8f;

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly Derby derby;
        readonly Surroundings surroundings;
        readonly PowerUpSense powerUpSense;
        readonly Random random;
        readonly float pace;
        readonly float reaction;
        readonly float whim;
        readonly float metresToSeeCrate;

        Vehicle hunted;
        float secondsLeftToHunt;
        float secondsLeftOfRunUp;
        float secondsSinceGreen;
        float secondsStuck;
        float secondsLeftToGetAway;
        // 1 is forwards and -1 backwards.
        float wayOut;

        /// <param name="seed">Makes Bots of the same level differ a little.</param>
        public DerbyBot(Vehicle vehicle, Derby derby, BotLevel level, int seed)
        {
            this.vehicle = vehicle;
            this.derby = derby;
            body = vehicle.GetComponent<Rigidbody>();
            random = new Random(seed);
            // whim: m by which it misjudges who would be the easiest to hit.
            (pace, reaction, whim, metresToSeeCrate) = level switch
            {
                BotLevel.Easy => (0.65f, 1f, 40f, 14f),
                BotLevel.Medium => (0.82f, 0.7f, 25f, 20f),
                _ => (1f, 0.45f, 12f, 26f)
            };
            reaction *= Between(0.5f, 1f);
            surroundings = new Surroundings(body);
            powerUpSense = new PowerUpSense(vehicle, derby.Arena, reaction);
            // Whoever takes over a Vehicle that is already driving is awake.
            if (derby.Clock.IsRunning) secondsSinceGreen = reaction;
        }

        public VehicleInput ReadInput()
        {
            var seconds = Time.fixedDeltaTime;
            if (vehicle.IsHeld || vehicle.IsDriverless) return default;
            secondsSinceGreen += seconds;
            if (secondsSinceGreen < reaction) return default;
            if (IsGettingAway(seconds, out var away)) return away;

            Hunt(seconds);
            var goal = secondsLeftOfRunUp > 0f ? PlaceForRunUp() : CrateOnTheWay() ? CrateOnTheWay().transform.position : hunted ? PlaceToHit(hunted) : derby.Arena.Middle;
            var input = DrivePastWhatComesAlong(surroundings.AroundWhatStands(goal));
            input.UsePowerUp = powerUpSense.WantsToUse(IsTimeForTurbo, IsTimeForTurbo, seconds);
            return input;
        }

        /// <summary>Settles whom it goes for, and whether it needs a run-up first.</summary>
        void Hunt(float seconds)
        {
            secondsLeftToHunt -= seconds;
            secondsLeftOfRunUp -= seconds;
            var hasHit = hunted && DistanceTo(hunted.transform.position) < Touching;
            if (!hunted || secondsLeftToHunt <= 0f || hasHit || !IsWorthwhile(hunted))
            {
                hunted = ChooseAnother();
                secondsLeftToHunt = Between(ShortestHunt, LongestHunt);
            }
            if (!hunted || secondsLeftOfRunUp > 0f) return;
            var place = hunted.transform.position;
            if (DistanceTo(place) < TooCloseToTurn && Mathf.Abs(AngleTo(place)) > AngleToTurn) secondsLeftOfRunUp = LongestRunUp * Between(0.5f, 1f);
        }

        /// <summary>The one that takes the least time to hit, as far as it can tell. Another one than now, if there is any.</summary>
        Vehicle ChooseAnother()
        {
            return derby.Standings.Where(other => other != vehicle && other != hunted && IsWorthwhile(other) && derby.Arena.RoomAt(other.transform.position) > RoomToChoose)
                .OrderBy(other => DistanceTo(other.transform.position) + MetresPerDegree * Mathf.Abs(AngleTo(other.transform.position)) + Between(0f, whim))
                .FirstOrDefault();
        }

        /// <summary>Whether it gets something for hitting them.</summary>
        static bool IsWorthwhile(Vehicle other) => !other.IsDriverless && !other.GetComponent<PowerUps>().State.IsShielded;

        /// <summary>Where the other one will be by the time that it gets there.</summary>
        Vector3 PlaceToHit(Vehicle other)
        {
            var place = other.transform.position;
            var way = place - body.position;
            var velocity = other.GetComponent<Rigidbody>().linearVelocity;
            var approach = Mathf.Max(SlowestApproach, Vector3.Dot(body.linearVelocity - velocity, way.normalized));
            return derby.Arena.Inside(place + velocity * Mathf.Min(LongestLookAhead, way.magnitude / approach), RoomToEdge);
        }

        /// <summary>Straight on, but away from the edge.</summary>
        Vector3 PlaceForRunUp() => derby.Arena.Inside(body.position + Forward * MetresOfRunUp, RoomToTurn);

        /// <summary>Towards a place, unless an Obstacle that moves by itself would hit the Vehicle on the way. Then it goes the way that is least different and safe, or brakes.</summary>
        VehicleInput DrivePastWhatComesAlong(Vector3 place)
        {
            var input = DriveTowards(place);
            foreach (var timed in derby.TimedObstacles)
            {
                if (!timed) continue;
                var wanted = AngleTo(place);
                var mostRoom = RoomOnWay(timed, wanted, false);
                if (mostRoom > RoomToTimed) continue;
                for (var turn = 0f; turn <= 180f && mostRoom <= RoomToTimed; turn += DegreesBetweenWays)
                    foreach (var angle in new[] { wanted + turn, wanted - turn })
                        foreach (var brakes in new[] { false, true })
                        {
                            var room = RoomOnWay(timed, angle, brakes);
                            if (room <= mostRoom || mostRoom > RoomToTimed) continue;
                            mostRoom = room;
                            input = DriveTowards(body.position + Quaternion.Euler(0f, angle, 0f) * Forward * MetresOfRunUp);
                            if (brakes) input.Throttle = vehicle.ForwardSpeed > SlowerIsPushing ? -1f : 0f;
                        }
            }
            return input;
        }

        /// <summary>m that are left at the narrowest between the middles, if the Vehicle turns by an angle from now on. The edge of the Arena counts too.</summary>
        float RoomOnWay(TimedObstacle timed, float angle, bool brakes)
        {
            var place = Vector3.ProjectOnPlane(body.position, Vector3.up);
            var velocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            var speed = velocity.magnitude;
            var goal = Quaternion.Euler(0f, angle, 0f) * Forward;
            var way = speed > SlowerIsPushing ? velocity / speed : goal;
            var least = float.MaxValue;
            for (var seconds = 0f; seconds < SecondsToSeeTimed; seconds += SecondsBetweenLooks)
            {
                least = Mathf.Min(least, Vector3.Distance(place, Vector3.ProjectOnPlane(timed.PoseIn(seconds).position, Vector3.up)));
                if (derby.Arena.RoomAt(place) < RoomToEdge / 2f) speed = 0f;
                var turn = Mathf.Min(FastestTurn, vehicle.Stats.grip * derby.Venue.Grip * SafeShareOfGrip / Mathf.Max(1f, speed) * Mathf.Rad2Deg) * SecondsBetweenLooks;
                way = Vector3.RotateTowards(way, goal, turn * Mathf.Deg2Rad, 0f);
                speed = brakes ? Mathf.Max(0f, speed - Braking * SecondsBetweenLooks) : Mathf.Max(speed, SlowestTurn);
                place += way * (speed * SecondsBetweenLooks);
            }
            return least;
        }

        /// <summary>One that is hardly a detour. Null if it sees none or has no room for it.</summary>
        PowerUpCrate CrateOnTheWay()
        {
            if (!powerUpSense.HasRoom) return null;
            PowerUpCrate nearest = null;
            foreach (var crate in PowerUpCrate.All)
            {
                var place = crate.transform.position;
                if (!crate.IsThere || DistanceTo(place) > metresToSeeCrate || Mathf.Abs(AngleTo(place)) > WidestToCrate) continue;
                if (!nearest || DistanceTo(place) < DistanceTo(nearest.transform.position)) nearest = crate;
            }
            return nearest;
        }

        /// <summary>When it has somebody right in front of it and room to get faster.</summary>
        bool IsTimeForTurbo => hunted && secondsLeftOfRunUp <= 0f && DistanceTo(hunted.transform.position) > ClosestForTurbo && Mathf.Abs(AngleTo(PlaceToHit(hunted))) < WidestForTurbo;

        /// <summary>As fast as the curve to there allows.</summary>
        VehicleInput DriveTowards(Vector3 place)
        {
            var angle = AngleTo(place);
            var steer = Mathf.Clamp(angle / 20f, -1f, 1f);
            var radius = DistanceTo(place) / (2f * Mathf.Max(0.01f, Mathf.Sin(Mathf.Min(90f, Mathf.Abs(angle)) * Mathf.Deg2Rad)));
            var speed = Mathf.Max(SlowestTurn, Mathf.Min(vehicle.Stats.topSpeed * (powerUpSense.IsRushing ? Vehicle.TurboSpeedFactor : 1f), Mathf.Sqrt(vehicle.Stats.grip * derby.Venue.Grip * SafeShareOfGrip * radius)));
            if (Mathf.Abs(angle) > 90f) speed = SlowestTurn;
            return new VehicleInput
            {
                Steer = vehicle.ForwardSpeed < -SlowerIsStuck ? -steer : steer,
                Throttle = Mathf.Clamp((pace * speed - vehicle.ForwardSpeed) / 2f, -1f, 1f)
            };
        }

        /// <summary>Gets away from what it is stuck at: backwards first, and the other way as soon as that is blocked too.</summary>
        /// <returns>Whether it is busy with that.</returns>
        bool IsGettingAway(float seconds, out VehicleInput input)
        {
            input = default;
            secondsStuck = Mathf.Abs(vehicle.ForwardSpeed) < SlowerIsPushing ? secondsStuck + seconds : 0f;
            secondsLeftToGetAway -= seconds;
            var isBusy = secondsLeftToGetAway > 0f;
            if (secondsStuck > (isBusy ? SecondsUntilOtherWay : SecondsUntilGettingAway))
            {
                wayOut = isBusy ? -wayOut : -1f;
                secondsStuck = 0f;
                // Never in step with another one that is stuck at the same place.
                secondsLeftToGetAway = SecondsToGetAway * Between(0.7f, 1.4f);
                hunted = null;
                isBusy = true;
            }
            // Either way it turns towards the middle.
            if (isBusy) input = new VehicleInput { Throttle = wayOut, Steer = wayOut * Mathf.Clamp(AngleTo(derby.Arena.Middle) / 20f, -1f, 1f) };
            return isBusy;
        }

        Vector3 Forward => Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;

        float DistanceTo(Vector3 place) => Vector3.Distance(place, body.position);

        float AngleTo(Vector3 place) => Vector3.SignedAngle(Forward, Vector3.ProjectOnPlane(place - body.position, Vector3.up), Vector3.up);

        float Between(float least, float most) => Mathf.Lerp(least, most, (float)random.NextDouble());
    }
}
