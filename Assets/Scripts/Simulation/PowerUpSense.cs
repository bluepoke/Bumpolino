using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Tells a Bot when the Power-Up that it carries is of use.</summary>
    sealed class PowerUpSense
    {
        // All in m unless they are named otherwise.
        const int StraightForTurbo = 60;
        const float ClearForTurbo = 15f;
        const float ClosestForOil = 5f;
        const float FarthestForOil = 18f;
        const float WidthOfWay = 3f;
        const float ReachOfThreat = 9f;
        const float SpeedOfThreat = 3f;
        const float ReachOfGiant = 18f;
        const float WidthOfGiant = 4f;
        const float ClosestForGlove = 4f;
        const int StraightForMagnet = 45;
        const float ClosestForMagnet = 10f;
        const float CloseEnoughForHorn = 6.5f;

        // m/s
        const float SlowestToSwapWith = 5f;

        // The part of the flight in which it is high enough.
        const float EarliestOverhead = 0.3f;
        const float LatestOverhead = 0.75f;
        const float SlowestForHop = 12f;
        const float WidthInTheWay = 2.2f;
        const float RoomToLand = 2f;

        static readonly Collider[] Found = new Collider[64];

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly PowerUps powerUps;
        readonly Venue venue;
        readonly float reaction;
        readonly System.Func<Vehicle, bool> isFriend;

        float secondsSuitable;

        /// <param name="reaction">s until it uses an opportunity.</param>
        /// <param name="isFriend">Whom it does no harm. Nobody if there is none.</param>
        public PowerUpSense(Vehicle vehicle, Venue venue, float reaction, System.Func<Vehicle, bool> isFriend = null)
        {
            this.isFriend = isFriend ?? (_ => false);
            this.vehicle = vehicle;
            this.venue = venue;
            this.reaction = reaction / 2f;
            body = vehicle.GetComponent<Rigidbody>();
            powerUps = vehicle.GetComponent<PowerUps>();
        }

        public bool HasRoom => PowerUpRules.HasRoom(powerUps.State);

        /// <summary>Whether a Turbo or a magnet makes it faster than usual.</summary>
        public bool IsRushing => powerUps.State.HasTurbo || powerUps.PulledTo;

        /// <summary>Whether nobody is in the way of a Turbo on the road.</summary>
        /// <param name="straightAhead">m that it could drive at full speed.</param>
        public bool IsFreeForTurbo(int straightAhead) => straightAhead >= StraightForTurbo && !IsAnybodyWithin(-1f, ClearForTurbo, WidthOfWay);

        /// <summary>Whether it can be pulled along the road without getting too fast for a corner.</summary>
        /// <param name="straightAhead">m that it could drive at full speed.</param>
        public static bool IsFreeForMagnet(int straightAhead) => straightAhead >= StraightForMagnet;

        /// <param name="isTimeForTurbo">Depends on what it is up to.</param>
        /// <param name="isTimeForMagnet">Likewise.</param>
        public bool WantsToUse(bool isTimeForTurbo, bool isTimeForMagnet, float seconds)
        {
            secondsSuitable = IsSuitable(isTimeForTurbo, isTimeForMagnet) ? secondsSuitable + seconds : 0f;
            // Has to press the button anew each time.
            return secondsSuitable >= reaction && !powerUps.State.IsButtonDown;
        }

        bool IsSuitable(bool isTimeForTurbo, bool isTimeForMagnet) => powerUps.State.Carried switch
        {
            PowerUp.Turbo => isTimeForTurbo,
            PowerUp.OilSlick => IsAnybodyWithin(-FarthestForOil, -ClosestForOil, WidthOfWay, isTarget: true),
            PowerUp.Shield => IsThreatened(),
            PowerUp.GiantCar => IsAnybodyWithin(0f, ReachOfGiant, WidthOfGiant, isTarget: true),
            PowerUp.JumpSpring => CanHopOverSomething(),
            PowerUp.BoxingGlove => powerUps.VehicleAhead() is { } target && !IsFriend(target) && !target.State.IsShielded && OffsetOf(target).z > ClosestForGlove,
            PowerUp.Magnet => isTimeForMagnet && powerUps.VehicleToPullTo() is { } next && OffsetOf(next).z > ClosestForMagnet && Mathf.Abs(OffsetOf(next).x) < WidthOfGiant,
            PowerUp.BeeSwarm => powerUps.FirstOne() is { } first && !first.State.IsShielded,
            // Not to be stuck itself then, or in a Refuelling Bay.
            PowerUp.Swap => powerUps.OneToSwapWith() is { } ahead && ahead.ForwardSpeed > SlowestToSwapWith,
            PowerUp.ScareHorn => powerUps.State.AreBeesComing || powerUps.State.HasBees || CanScareSomebody(),
            _ => false
        };

        bool IsFriend(PowerUps other) => isFriend(other.GetComponent<Vehicle>());

        bool CanScareSomebody()
        {
            foreach (var other in PowerUps.All)
            {
                var way = other.transform.position - body.position;
                if (other != powerUps && !IsFriend(other) && !other.State.IsShielded && way.magnitude < CloseEnoughForHorn && !Bridge.IsBetweenLevels(way)) return true;
            }
            return false;
        }

        /// <param name="from">m in front of the Vehicle, negative behind it.</param>
        /// <param name="width">m to either side.</param>
        /// <param name="isTarget">Whether friends don't count.</param>
        bool IsAnybodyWithin(float from, float to, float width, bool isTarget = false)
        {
            foreach (var other in PowerUps.All)
            {
                if (other == powerUps || isTarget && IsFriend(other) || Bridge.IsBetweenLevels(other.transform.position - body.position)) continue;
                var offset = OffsetOf(other);
                if (offset.z > from && offset.z < to && Mathf.Abs(offset.x) < width) return true;
            }
            return false;
        }

        /// <summary>Somebody comes closer fast, or is large.</summary>
        bool IsThreatened()
        {
            foreach (var other in PowerUps.All)
            {
                if (other == powerUps) continue;
                var way = body.position - other.transform.position;
                if (way.magnitude > ReachOfThreat || Bridge.IsBetweenLevels(way)) continue;
                var approach = Vector3.Dot(other.GetComponent<Rigidbody>().linearVelocity - body.linearVelocity, way.normalized);
                if (approach > SpeedOfThreat || PowerUpRules.ShareOfGiant(other.State) > 0f) return true;
            }
            return false;
        }

        /// <summary>A puddle or something slower is right in front of it and there is room to land behind that.</summary>
        bool CanHopOverSomething()
        {
            var pace = vehicle.ForwardSpeed;
            if (pace < SlowestForHop) return false;

            var ahead = body.rotation * Vector3.forward;
            if (!venue.CanLandAt(body.position + ahead * (pace * PowerUps.SecondsOfHop), ahead)) return false;

            var isInTheWay = venue.IsPuddleBelow(body.position + ahead * ((EarliestOverhead + LatestOverhead) / 2f * PowerUps.SecondsOfHop * pace));
            var count = Physics.OverlapSphereNonAlloc(body.position, pace * PowerUps.SecondsOfHop + RoomToLand, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!(Found[i].attachedRigidbody is { } other) || other == body || Bridge.IsBetweenLevels(other.position - body.position)) continue;
                var offset = Quaternion.Inverse(body.rotation) * (other.position - body.position);
                if (Mathf.Abs(offset.x) > WidthInTheWay) continue;
                var secondsUntil = offset.z / Mathf.Max(1f, pace - Vector3.Dot(other.linearVelocity, ahead));
                isInTheWay |= secondsUntil > EarliestOverhead * PowerUps.SecondsOfHop && secondsUntil < LatestOverhead * PowerUps.SecondsOfHop;
            }
            return isInTheWay;
        }

        /// <summary>Where another one is, as seen from this Vehicle.</summary>
        Vector3 OffsetOf(PowerUps other) => Quaternion.Inverse(body.rotation) * (other.transform.position - body.position);
    }
}
