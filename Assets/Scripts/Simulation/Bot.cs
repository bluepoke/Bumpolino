using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Drives a Vehicle along the Racing Line with the same input as a Player. Gives way to what is in front of it,
    /// except when it feels like a Bump, and backs out of where it is stuck.
    /// </summary>
    public sealed class Bot : IVehicleControls
    {
        const float SafeShareOfGrip = 0.85f;
        const float BrakingDeceleration = 22f;
        const float SlowestCorner = 9f;
        const int PointsAcrossBend = 5;
        const int PointsToSearch = 15;

        const float RoomToEdge = 1.4f;
        const float RoomToPass = 2.9f;
        const float RoomToPassLoose = 2f;
        // Between the middle of the Vehicle and the side of what it passes.
        const float RoomBesideScenery = 1.7f;
        const float LaneChangeSpeed = 6f;
        const float SecondsToLookAhead = 0.9f;
        const float LeastDistanceToKeep = 5f;

        // m from the middle of a Vehicle to that of what it is about to touch, and how much slower it gets then.
        const float TooClose = 4.9f;
        const float SlowerToGetClear = 1.5f;
        const float WidthToGetClear = 2.2f;
        const float MetresToBrake = 18f;
        const float SlowestToTurnAside = 6f;

        const float SecondsUntilBackingOut = 0.8f;
        const float SecondsToBackOut = 1.1f;
        const float SlowerIsStuck = 1f;
        // Faster than it pushes a standing Vehicle along, which leads nowhere either.
        const float SlowerIsPushing = 1.8f;

        const float SecondsToGoAround = 2.5f;

        // m from the middle of a Vehicle to that of one that is side by side with it.
        const float SideBySide = 2.7f;
        const float LengthSideBySide = 3.4f;
        const float SecondsToLetGo = 0.6f;

        const int PointsPastCheckpoint = 4;
        // Room enough to turn around before it.
        const int PointsBeforeCheckpoint = 16;
        const float SpeedOnWayBack = 12f;
        const float CloseEnough = 6f;
        const float MetresToSeeOncoming = 12f;
        const float MetresToSeeFixed = 20f;

        const float ShareOfSpeedBesideLine = 0.88f;

        const float SecondsOfBumping = 2.5f;
        const float MetresToBump = 9f;

        static readonly Collider[] Found = new Collider[64];

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly Track track;
        readonly Func<int?> dueCheckpoint;
        readonly Random random;
        readonly float reaction;
        readonly float secondsBetweenBumps;
        readonly float[] speeds;
        readonly HashSet<Rigidbody> others = new HashSet<Rigidbody>();
        readonly List<Collider> scenery = new List<Collider>();

        int nearest;
        int? wayBackTo;
        float shift;
        float secondsSinceGreen;
        float secondsStuck;
        float secondsLeftToBackOut;
        float secondsUntilBumping;
        float secondsLeftToGoAround;
        float secondsUntilLettingGo;
        float sideToGoAround;
        bool seesImmovable;

        /// <param name="seed">Makes Bots of the same level differ a little.</param>
        /// <param name="dueCheckpoint">Tells which one it must not miss in a Race, if any, so that it doesn't leave out a part of the Track.</param>
        public Bot(Vehicle vehicle, Track track, BotLevel level, int seed, Func<int?> dueCheckpoint = null)
        {
            this.vehicle = vehicle;
            this.track = track;
            this.dueCheckpoint = dueCheckpoint;
            sideToGoAround = seed % 2 == 0 ? 1f : -1f;
            body = vehicle.GetComponent<Rigidbody>();
            random = new Random(seed);
            var (pace, slowestReaction, bumping) = level switch
            {
                BotLevel.Easy => (0.7f, 1f, 18f),
                BotLevel.Medium => (0.84f, 0.7f, 12f),
                _ => (1f, 0.45f, 8f)
            };
            reaction = slowestReaction * Between(0.5f, 1f);
            secondsBetweenBumps = bumping;
            secondsUntilBumping = bumping * Between(0.5f, 1.5f);
            speeds = SpeedsAlong(pace * Between(0.97f, 1f));
            nearest = track.NearestPoint(body.position);
            secondsUntilLettingGo = Patience();
        }

        public VehicleInput ReadInput()
        {
            var seconds = Time.fixedDeltaTime;
            nearest = Follow(nearest);
            if (vehicle.IsHeld || vehicle.IsDriverless) return default;
            secondsSinceGreen += seconds;
            secondsLeftToGoAround -= seconds;
            if (secondsSinceGreen < reaction) return default;
            if (IsBackingOut(seconds)) return new VehicleInput { Throttle = -1f, Steer = -Mathf.Sign(AngleTo(PlaceAhead(4))) };

            var input = WayBack() is { } place ? DriveBackTo(place) : FollowRacingLine(seconds);
            if (LetsGo(input.Steer, seconds)) input.Throttle = -1f;
            return input;
        }

        VehicleInput FollowRacingLine(float seconds)
        {
            var speed = SpeedAhead();
            var isBumping = Bumps(seconds, out var target);
            if (isBumping) return DriveTowards(target, speed);

            var wanted = GiveWay(ref speed);
            GetClear(ref speed);
            if (secondsLeftToGoAround > 0f && !seesImmovable) wanted = sideToGoAround * WidestLane - LaneOf(track.RacingLine[nearest], nearest);
            // The corners are tighter there.
            if (Mathf.Abs(shift) > 1f) speed *= ShareOfSpeedBesideLine;
            shift = Mathf.MoveTowards(shift, wanted, LaneChangeSpeed * seconds);
            return DriveTowards(AroundWhatStands(PlaceAhead(5 + (int)(Mathf.Max(0f, vehicle.ForwardSpeed) * 0.2f))), speed);
        }

        VehicleInput DriveTowards(Vector3 place, float speed)
        {
            var angle = AngleTo(place);
            var steer = Mathf.Clamp(angle / 20f, -1f, 1f);
            // Turns around on the spot rather than in a wide curve.
            if (Mathf.Abs(angle) > 60f) speed = Mathf.Min(speed, SlowestCorner);
            return new VehicleInput
            {
                Steer = vehicle.ForwardSpeed < -SlowerIsStuck ? -steer : steer,
                Throttle = Mathf.Clamp((speed - vehicle.ForwardSpeed) / 2f, -1f, 1f)
            };
        }

        /// <summary>Stays on its part of the road even if another one is closer, unless it was carried away.</summary>
        int Follow(int last)
        {
            var best = last;
            for (var i = last - PointsToSearch; i <= last + PointsToSearch; i++)
                if (DistanceTo(track.CentreLine[Wrap(i)]) < DistanceTo(track.CentreLine[Wrap(best)])) best = i;
            return DistanceTo(track.CentreLine[Wrap(best)]) < 2f * track.RoadWidth ? Wrap(best) : track.NearestPoint(body.position);
        }

        /// <summary>A place in front of the Checkpoint that it must not miss if it has got past that without passing it.</summary>
        Vector3? WayBack()
        {
            if (!(dueCheckpoint?.Invoke() is { } due)) return null;

            var checkpoint = track.PointOf(due);
            var pointsPast = Wrap(nearest - checkpoint);
            var isPast = pointsPast >= PointsPastCheckpoint && pointsPast < track.CentreLine.Count / 2;
            // Keeps going back until it is there, instead of turning around again as soon as it comes closer.
            if (wayBackTo != due) wayBackTo = isPast ? due : (int?)null;
            if (wayBackTo == null) return null;

            var goal = Wrap(checkpoint - PointsBeforeCheckpoint);
            if (DistanceTo(track.CentreLine[goal]) > CloseEnough) return track.CentreLine[goal];
            // Has come across the grass and not along the road, so it has to be told where it is.
            nearest = goal;
            wayBackTo = null;
            return null;
        }

        /// <summary>Drives beside whoever comes along on the way there, and gets clear of whoever drives away.</summary>
        VehicleInput DriveBackTo(Vector3 place)
        {
            var speed = SpeedOnWayBack;
            LookAround(MetresToSeeOncoming);
            foreach (var other in others)
            {
                var offset = OffsetOf(other);
                if (offset.z < 0f || Mathf.Abs(offset.x) > RoomToPass) continue;
                var paceAway = Vector3.Dot(other.linearVelocity, body.rotation * Vector3.forward);
                if (paceAway > SlowerToGetClear)
                {
                    // Whoever follows it never gets back, and whoever pushes against it cannot turn around.
                    if (offset.z < TooClose) speed = Mathf.Min(speed, paceAway - SlowerToGetClear);
                    continue;
                }
                var awayFromIt = offset.x > 0f ? Vector3.left : Vector3.right;
                return DriveTowards(other.position + body.rotation * awayFromIt * RoomToPass, speed);
            }
            return DriveTowards(AroundWhatStands(place), speed);
        }

        /// <summary>
        /// The place itself, or one beside a fixed Obstacle or Scenery that stands between it and the Vehicle. There is one if the
        /// Vehicle comes from beside the road or has just backed out.
        /// </summary>
        Vector3 AroundWhatStands(Vector3 place)
        {
            var way = Vector3.ProjectOnPlane(place - body.position, Vector3.up);
            var ahead = way.normalized;
            var right = Vector3.Cross(Vector3.up, ahead);
            LookAround(Mathf.Min(way.magnitude, MetresToSeeFixed));
            Rigidbody nearestOne = null;
            foreach (var other in others)
            {
                var offset = other.position - body.position;
                var isBetween = Vector3.Dot(offset, ahead) > 0f && Mathf.Abs(Vector3.Dot(offset, right)) < RoomToPass;
                if (other.isKinematic && other.linearVelocity.magnitude < SlowerIsStuck && isBetween && (!nearestOne || DistanceTo(other.position) < DistanceTo(nearestOne.position))) nearestOne = other;
            }
            var metres = nearestOne ? Vector3.Dot(nearestOne.position - body.position, ahead) : way.magnitude;
            if (BesideScenery(ahead, right, metres) is { } beside) return beside;
            if (!nearestOne) return place;
            var side = Vector3.Dot(nearestOne.position - body.position, right) > 0f ? -1f : 1f;
            return nearestOne.position + right * side * RoomToPass;
        }

        /// <summary>A place beside the first Scenery on the way within some metres, or null if there is none. It can be far wider than an Obstacle.</summary>
        Vector3? BesideScenery(Vector3 ahead, Vector3 right, float metres)
        {
            Vector3? place = null;
            foreach (var part in scenery)
            {
                var bounds = part.bounds;
                var middle = bounds.center - body.position;
                var (along, across) = (Vector3.Dot(middle, ahead), Vector3.Dot(middle, right));
                var front = along - HalfOf(bounds, ahead);
                var reach = HalfOf(bounds, right) + RoomBesideScenery;
                if (front >= metres || along + HalfOf(bounds, ahead) < 0f || Mathf.Abs(across) >= reach) continue;
                metres = front;
                var side = across > 0f ? -1f : 1f;
                place = body.position + ahead * Mathf.Max(front, RoomBesideScenery) + right * (across + side * reach);
            }
            return place;
        }

        /// <summary>How far it reaches from its middle in a direction.</summary>
        static float HalfOf(Bounds bounds, Vector3 direction) =>
            Mathf.Abs(bounds.extents.x * direction.x) + Mathf.Abs(bounds.extents.z * direction.z);

        bool IsBackingOut(float seconds)
        {
            secondsLeftToBackOut -= seconds;
            if (secondsLeftToBackOut > 0f) return true;

            secondsStuck = Mathf.Abs(vehicle.ForwardSpeed) < SlowerIsPushing ? secondsStuck + seconds : 0f;
            if (secondsStuck < SecondsUntilBackingOut) return false;
            secondsStuck = 0f;
            // Never in step with another one that is stuck at the same place.
            secondsLeftToBackOut = SecondsToBackOut * Between(0.6f, 1.6f);
            secondsLeftToGoAround = secondsLeftToBackOut + SecondsToGoAround;
            secondsUntilBumping = Mathf.Max(secondsUntilBumping, secondsLeftToGoAround);
            sideToGoAround = -sideToGoAround;
            return true;
        }

        /// <summary>
        /// Two that steer against each other would push each other straight on for ever. Whoever loses patience first
        /// brakes and lets the other one go.
        /// </summary>
        bool LetsGo(float steer, float seconds)
        {
            if (secondsUntilLettingGo > 0f && !IsPressedAgainst(Mathf.Sign(steer)))
            {
                secondsUntilLettingGo = Patience();
                return false;
            }
            secondsUntilLettingGo -= seconds;
            if (secondsUntilLettingGo < -SecondsToLetGo) secondsUntilLettingGo = Patience();
            return secondsUntilLettingGo <= 0f;
        }

        bool IsPressedAgainst(float side)
        {
            LookAround(LengthSideBySide);
            foreach (var other in others)
            {
                var offset = OffsetOf(other);
                if (Mathf.Abs(offset.z) < LengthSideBySide && offset.x * side > 0f && offset.x * side < SideBySide) return true;
            }
            return false;
        }

        bool IsOnRoad(Vector3 place) => Mathf.Abs(LaneOf(place, track.NearestPoint(place, nearest))) < track.RoadWidth / 2f;

        float Patience() => Between(0.5f, 1.5f);

        /// <summary>Now and then it goes for a Vehicle close in front of it.</summary>
        bool Bumps(float seconds, out Vector3 target)
        {
            target = default;
            secondsUntilBumping -= seconds;
            if (secondsUntilBumping > 0f) return false;
            if (secondsUntilBumping < -SecondsOfBumping) secondsUntilBumping = secondsBetweenBumps * Between(0.5f, 1.5f);

            LookAround(MetresToBump);
            foreach (var other in others)
            {
                var offset = OffsetOf(other);
                if (offset.z < 0.5f || !other.GetComponent<Vehicle>() || !IsOnRoad(other.position)) continue;
                target = other.position + other.linearVelocity * 0.2f;
                return true;
            }
            return false;
        }

        /// <summary>How far beside the Racing Line there is room. Slows down if there is none.</summary>
        float GiveWay(ref float speed)
        {
            var pace = Mathf.Max(0f, vehicle.ForwardSpeed);
            var reach = LeastDistanceToKeep + pace * SecondsToLookAhead;
            LookAround(reach);
            var line = LaneOf(track.RacingLine[nearest], nearest);
            var blocked = new List<InTheWay>();
            foreach (var other in others)
            {
                var point = track.NearestPoint(other.position, nearest);
                var metres = Vector3.Dot(other.position - body.position, track.ForwardAt(nearest));
                var othersPace = Vector3.Dot(other.linearVelocity, track.ForwardAt(point));
                var isInTheWay = metres > -2f && metres < LeastDistanceToKeep + Mathf.Max(0f, pace - othersPace) * SecondsToLookAhead * 1.5f;
                if (isInTheWay && Vector3.Distance(track.CentreLine[point], other.position) < track.RoadWidth)
                    blocked.Add(new InTheWay
                    {
                        Lane = LaneOf(other.position, point),
                        Metres = metres,
                        Pace = othersPace,
                        IsLoose = other.GetComponent<LooseObstacle>(),
                        IsImmovable = other.isKinematic
                    });
            }
            seesImmovable = blocked.Exists(other => other.IsImmovable);

            if (blocked.Count == 0) return 0f;

            var here = LaneOf(body.position, nearest);
            if (FreeLane(blocked) is { } lane) return lane - line;
            // Better to push something loose away than to wait behind it.
            blocked.RemoveAll(other => other.IsLoose);
            if (FreeLane(blocked) is { } laneOverLoose) return laneOverLoose - line;

            foreach (var other in blocked)
                if (other.Metres > 0f && Mathf.Abs(other.Lane - here) < RoomToPass) speed = Mathf.Min(speed, Mathf.Max(2f, other.Pace));
            return shift;
        }

        /// <summary>
        /// Brakes in time for what is slower and right in front of it, and then falls back a little. Whoever pushes against
        /// something that drives on cannot turn aside any more, and several Vehicles in a row push each other straight
        /// off the road.
        /// </summary>
        void GetClear(ref float speed)
        {
            LookAround(MetresToBrake);
            foreach (var other in others)
            {
                var offset = OffsetOf(other);
                if (offset.z < 0f || Mathf.Abs(offset.x) > WidthToGetClear || other.GetComponent<LooseObstacle>()) continue;

                var pace = Mathf.Max(0f, Vector3.Dot(other.linearVelocity, body.rotation * Vector3.forward));
                var metresLeft = offset.z - TooClose;
                if (metresLeft < 0f && pace > SlowerToGetClear) speed = Mathf.Min(speed, pace - SlowerToGetClear);
                else speed = Mathf.Min(speed, Mathf.Max(SlowestToTurnAside, Mathf.Sqrt(pace * pace + 2f * BrakingDeceleration * Mathf.Max(0f, metresLeft))));
            }
        }

        /// <summary>The one that is the shortest detour, or null if all are blocked.</summary>
        float? FreeLane(List<InTheWay> blocked)
        {
            var line = LaneOf(track.RacingLine[nearest], nearest);
            var here = LaneOf(body.position, nearest);
            float? best = null;
            var cost = float.MaxValue;
            for (var lane = -WidestLane; lane <= WidestLane; lane += WidestLane / 6f)
            {
                var isFree = true;
                foreach (var other in blocked) isFree &= Mathf.Abs(other.Lane - lane) >= (other.IsLoose ? RoomToPassLoose : RoomToPass);
                var detour = Mathf.Abs(lane - line) + 0.5f * Mathf.Abs(lane - here);
                if (!isFree || detour >= cost) continue;
                (best, cost) = (lane, detour);
            }
            return best;
        }

        /// <summary>Notes the other Vehicles and all Obstacles within some metres, and the Scenery apart from them because it is never on the road.</summary>
        void LookAround(float metres)
        {
            others.Clear();
            scenery.Clear();
            var count = Physics.OverlapSphereNonAlloc(body.position, metres, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!(Found[i].attachedRigidbody is { } other) || other == body) continue;
                if (other.isKinematic && !other.GetComponent<Obstacle>() && !other.GetComponent<Vehicle>()) scenery.Add(Found[i]);
                else others.Add(other);
            }
        }

        /// <summary>Where another one is, as seen from this Vehicle.</summary>
        Vector3 OffsetOf(Rigidbody other) => Quaternion.Inverse(body.rotation) * (other.position - body.position);

        /// <summary>m from the middle of the road, as far out as it drives on purpose.</summary>
        float WidestLane => track.RoadWidth / 2f - RoomToEdge;

        float LaneOf(Vector3 place, int point) => Vector3.Dot(place - track.CentreLine[point], track.RightAt(point));

        /// <summary>On the Racing Line, or beside it while something is in the way.</summary>
        Vector3 PlaceAhead(int points)
        {
            var point = Wrap(nearest + points);
            return track.PointBeside(point, Mathf.Clamp(LaneOf(track.RacingLine[point], point) + shift, -WidestLane, WidestLane));
        }

        float SpeedAhead() => speeds[Wrap(nearest + 1)];

        /// <summary>How fast it takes each point of the Racing Line, braking early enough for the corners.</summary>
        float[] SpeedsAlong(float pace)
        {
            var line = track.RacingLine;
            var along = new float[line.Count];
            for (var i = 0; i < along.Length; i++)
            {
                var before = Vector3.ProjectOnPlane(line[i] - line[Wrap(i - PointsAcrossBend)], Vector3.up);
                var after = Vector3.ProjectOnPlane(line[Wrap(i + PointsAcrossBend)] - line[i], Vector3.up);
                var bend = Vector3.Angle(before, after) * Mathf.Deg2Rad / ((before.magnitude + after.magnitude) / 2f);
                var holdable = Mathf.Sqrt(vehicle.Stats.grip * SafeShareOfGrip / Mathf.Max(bend, 0.001f));
                along[i] = pace * Mathf.Clamp(holdable, SlowestCorner, vehicle.Stats.topSpeed);
            }
            for (var i = 2 * along.Length - 1; i >= 0; i--)
            {
                var next = along[Wrap(i + 1)];
                var metres = Vector3.Distance(line[Wrap(i)], line[Wrap(i + 1)]);
                along[Wrap(i)] = Mathf.Min(along[Wrap(i)], Mathf.Sqrt(next * next + 2f * BrakingDeceleration * metres));
            }
            return along;
        }

        float DistanceTo(Vector3 place) => Vector3.Distance(place, body.position);

        float AngleTo(Vector3 place) => Vector3.SignedAngle(
            Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up), Vector3.ProjectOnPlane(place - body.position, Vector3.up), Vector3.up);

        int Wrap(int point) => (point % track.CentreLine.Count + track.CentreLine.Count) % track.CentreLine.Count;

        float Between(float least, float most) => Mathf.Lerp(least, most, (float)random.NextDouble());

        struct InTheWay
        {
            /// <summary>m from the middle of the road, positive to the right.</summary>
            public float Lane;
            /// <summary>m ahead, negative if it is already behind.</summary>
            public float Metres;
            /// <summary>m/s along the road.</summary>
            public float Pace;
            public bool IsLoose;
            /// <summary>Does not give way, whether it stands or drives.</summary>
            public bool IsImmovable;
        }
    }
}
