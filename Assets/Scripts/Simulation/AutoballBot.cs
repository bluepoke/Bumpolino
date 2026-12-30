using Bumpolino.Rules;
using UnityEngine;
using Random = System.Random;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Drives a Vehicle in Autoball with the same input as a Player. Always goes for the Ball: gets behind it as seen from the
    /// Goal of the others, and then pushes it there. Collects Power-Ups on the way and uses them.
    /// </summary>
    sealed class AutoballBot : IVehicleControls
    {
        // m between the Ball and the middle of a Vehicle that is about to push it.
        const float RoomToRunUp = 6f;

        // m from the middle of the Vehicle to the edge of the Ball when it drives around it.
        const float RoomBesideBall = 2.5f;

        // Degrees between the way to the Ball and the way from there to the Goal, up to which it is worth pushing.
        const float WidestToPush = 50f;

        const float RoomToEdge = 2.5f;
        const float LongestLookAhead = 0.8f;
        const float WidestForTurbo = 10f;
        const float ClosestForTurbo = 10f;

        // Whoever comes too close to the Ball does not care for a crate.
        const float ClosestForCrate = 14f;

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly Autoball autoball;
        readonly PowerUpSense powerUpSense;
        readonly ArenaDriving driving;
        readonly float reaction;
        readonly float wrongBy;

        float secondsSinceGreen;

        /// <param name="seed">Makes Bots of the same level differ a little.</param>
        public AutoballBot(Vehicle vehicle, Autoball autoball, BotLevel level, int seed)
        {
            this.vehicle = vehicle;
            this.autoball = autoball;
            body = vehicle.GetComponent<Rigidbody>();
            var random = new Random(seed);
            // whim: m by which it misses the place where it should hit the Ball.
            var (pace, slowness, whim, metresToSeeCrate) = level switch
            {
                BotLevel.Easy => (0.65f, 1f, 1.4f, 10f),
                BotLevel.Medium => (0.82f, 0.7f, 0.8f, 14f),
                _ => (1f, 0.45f, 0.3f, 18f)
            };
            reaction = slowness * Mathf.Lerp(0.5f, 1f, (float)random.NextDouble());
            wrongBy = whim * Mathf.Lerp(-1f, 1f, (float)random.NextDouble());
            powerUpSense = new PowerUpSense(vehicle, autoball.Arena, reaction);
            driving = new ArenaDriving(vehicle, autoball.Arena, powerUpSense, random, pace, metresToSeeCrate);
            // Whoever takes over a Vehicle that is already driving is awake.
            if (autoball.Clock.IsRunning) secondsSinceGreen = reaction;
        }

        public VehicleInput ReadInput()
        {
            var seconds = Time.fixedDeltaTime;
            if (vehicle.IsHeld || vehicle.IsDriverless) return default;
            secondsSinceGreen += seconds;
            if (secondsSinceGreen < reaction) return default;
            if (driving.IsGettingAway(seconds, out var away, out _)) return away;

            var goal = PlaceToDriveTo(out var pushes);
            if (!pushes && driving.DistanceTo(goal) > ClosestForCrate && driving.CrateOnTheWay() is { } crate) goal = crate.transform.position;
            var input = driving.DriveTowards(goal);
            var isTimeForTurbo = pushes && driving.DistanceTo(goal) > ClosestForTurbo && Mathf.Abs(driving.AngleTo(goal)) < WidestForTurbo;
            input.UsePowerUp = powerUpSense.WantsToUse(isTimeForTurbo, isTimeForMagnet: false, seconds);
            return input;
        }

        /// <param name="pushes">Whether it only has to go straight on through the Ball.</param>
        Vector3 PlaceToDriveTo(out bool pushes)
        {
            pushes = false;
            if (!autoball.Ball) return autoball.Arena.Middle;
            var here = Flat(body.position);
            var ball = PlaceOfBall(here);
            var other = autoball.TeamOf(vehicle) == Team.Stripes ? Team.Dots : Team.Stripes;
            var wayToGoal = (Flat(autoball.GoalOf(other)) - ball).normalized;
            var wayToBall = ball - here;
            var beside = Vector3.Cross(Vector3.up, wayToGoal);
            pushes = Vector3.Angle(wayToBall, wayToGoal) < WidestToPush;
            // The further it is beside the way to the Goal, the further it hits the Ball on that side, so that it goes there.
            if (pushes) return ball - wayToGoal * (autoball.Ball.Radius * 0.7f) + beside * (Vector3.Dot(here - ball, beside) * 0.15f + wrongBy);

            var behind = ball - wayToGoal * (autoball.Ball.Radius + RoomToRunUp);
            // Around the Ball instead of pushing it the wrong way.
            var room = autoball.Ball.Radius + RoomBesideBall;
            var isInTheWay = Vector3.Dot(here - ball, wayToGoal) > -autoball.Ball.Radius;
            var side = Vector3.Dot(here - ball, beside) > 0f ? 1f : -1f;
            var place = isInTheWay ? ball + beside * (side * room) - wayToGoal * RoomBesideBall : behind;
            return autoball.Arena.Inside(place, RoomToEdge);
        }

        /// <summary>By the time that it gets there.</summary>
        Vector3 PlaceOfBall(Vector3 here)
        {
            var place = Flat(autoball.Ball.Body.position);
            var seconds = Mathf.Min(LongestLookAhead, Vector3.Distance(place, here) / Mathf.Max(ArenaDriving.SlowestTurn, body.linearVelocity.magnitude));
            return Flat(autoball.Arena.Inside(place + Flat(autoball.Ball.Body.linearVelocity) * seconds, autoball.Ball.Radius));
        }

        Vector3 Flat(Vector3 place) => new Vector3(place.x, 0f, place.z);
    }
}
