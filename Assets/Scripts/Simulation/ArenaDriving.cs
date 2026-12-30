using UnityEngine;
using Random = System.Random;

namespace Bumpolino.Simulation
{
    /// <summary>How a Bot drives in an Arena, whatever it is up to there: to a place, out of where it is stuck, and to a Power-Up on the way.</summary>
    sealed class ArenaDriving
    {
        const float SafeShareOfGrip = Surroundings.SafeShareOfGrip;

        /// <summary>m/s</summary>
        public const float SlowestTurn = 9f;

        const float SecondsUntilGettingAway = 0.3f;
        const float SecondsUntilOtherWay = 0.35f;
        const float SecondsToGetAway = 0.8f;
        const float SlowerIsStuck = Surroundings.SlowerIsStanding;
        const float SlowerIsPushing = Surroundings.SlowerIsPushing;

        const float WidestToCrate = 50f;

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly Arena arena;
        readonly PowerUpSense powerUpSense;
        readonly Random random;
        readonly float pace;
        readonly float metresToSeeCrate;

        float secondsStuck;
        float secondsLeftToGetAway;
        // 1 is forwards and -1 backwards.
        float wayOut;

        /// <param name="pace">Share of the speed that would be possible.</param>
        /// <param name="metresToSeeCrate">From there on it takes a detour for a Power-Up.</param>
        public ArenaDriving(Vehicle vehicle, Arena arena, PowerUpSense powerUpSense, Random random, float pace, float metresToSeeCrate)
        {
            this.vehicle = vehicle;
            this.arena = arena;
            this.powerUpSense = powerUpSense;
            this.random = random;
            this.pace = pace;
            this.metresToSeeCrate = metresToSeeCrate;
            body = vehicle.GetComponent<Rigidbody>();
        }

        public Vector3 Forward => Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;

        public float DistanceTo(Vector3 place) => Vector3.Distance(place, body.position);

        /// <summary>Degrees that it has to turn to face a place, positive to the right.</summary>
        public float AngleTo(Vector3 place) => Vector3.SignedAngle(Forward, Vector3.ProjectOnPlane(place - body.position, Vector3.up), Vector3.up);

        /// <summary>As fast as the curve to there allows.</summary>
        public VehicleInput DriveTowards(Vector3 place)
        {
            var angle = AngleTo(place);
            var steer = Mathf.Clamp(angle / 20f, -1f, 1f);
            var radius = DistanceTo(place) / (2f * Mathf.Max(0.01f, Mathf.Sin(Mathf.Min(90f, Mathf.Abs(angle)) * Mathf.Deg2Rad)));
            var speed = Mathf.Max(SlowestTurn, Mathf.Min(vehicle.Stats.topSpeed * (powerUpSense.IsRushing ? Vehicle.TurboSpeedFactor : 1f), Mathf.Sqrt(vehicle.Stats.grip * arena.Grip * SafeShareOfGrip * radius)));
            if (Mathf.Abs(angle) > 90f) speed = SlowestTurn;
            return new VehicleInput
            {
                Steer = vehicle.ForwardSpeed < -SlowerIsStuck ? -steer : steer,
                Throttle = Mathf.Clamp((pace * speed - vehicle.ForwardSpeed) / 2f, -1f, 1f)
            };
        }

        /// <summary>Gets away from what it is stuck at: backwards first, and the other way as soon as that is blocked too.</summary>
        /// <param name="hasJustNoticed">Whether it has noticed in this step that it is stuck.</param>
        /// <returns>Whether it is busy with that.</returns>
        public bool IsGettingAway(float seconds, out VehicleInput input, out bool hasJustNoticed)
        {
            input = default;
            secondsStuck = Mathf.Abs(vehicle.ForwardSpeed) < SlowerIsPushing ? secondsStuck + seconds : 0f;
            secondsLeftToGetAway -= seconds;
            var isBusy = secondsLeftToGetAway > 0f;
            hasJustNoticed = secondsStuck > (isBusy ? SecondsUntilOtherWay : SecondsUntilGettingAway);
            if (hasJustNoticed)
            {
                wayOut = isBusy ? -wayOut : -1f;
                secondsStuck = 0f;
                // Never in step with another one that is stuck at the same place.
                secondsLeftToGetAway = SecondsToGetAway * Mathf.Lerp(0.7f, 1.4f, (float)random.NextDouble());
                isBusy = true;
            }
            // Either way it turns towards the middle.
            if (isBusy) input = new VehicleInput { Throttle = wayOut, Steer = wayOut * Mathf.Clamp(AngleTo(arena.Middle) / 20f, -1f, 1f) };
            return isBusy;
        }

        /// <summary>One that is hardly a detour. Null if it sees none or has no room for it.</summary>
        public PowerUpCrate CrateOnTheWay()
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
    }
}
