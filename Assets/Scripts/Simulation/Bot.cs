using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Drives a Vehicle along the Racing Line with the same input as a Player. Gives way to what is in front of it,
    /// except when it feels like a Bump, and backs out of where it is stuck. Refuels in time and uses Power-Ups.
    /// </summary>
    public sealed class Bot : IVehicleControls
    {
        const float SafeShareOfGrip = Surroundings.SafeShareOfGrip;
        const float BrakingDeceleration = 22f;
        const float SlowestCorner = 9f;
        const int PointsAcrossBend = 5;
        const int PointsToSearch = 15;

        const float RoomToEdge = 1.4f;
        const float RoomToPass = Surroundings.RoomToPass;
        const float RoomToPassLoose = 2f;
        // Between the middle of the Vehicle and the side of what it passes.
        const float RoomBesideWall = 2.4f;
        const float LaneChangeSpeed = 6f;
        const float SecondsToLookAhead = 0.9f;
        const float LongestLookAhead = SecondsToLookAhead * 1.5f;
        const float LeastDistanceToKeep = 5f;

        // Less than a cannonball is above the road.
        const float SecondsBetweenLooks = 0.09f;

        // m that something is above the road for a Vehicle to pass below it.
        const float HeightToPassBelow = 3f;

        // m from the middle of a Vehicle to that of what it is about to touch, and how much slower it gets then.
        const float TooClose = 4.9f;
        const float SlowerToGetClear = 1.5f;
        const float WidthToGetClear = 2.2f;
        const float MetresToBrake = 18f;
        const float SlowestToTurnAside = 6f;

        const float SecondsUntilBackingOut = 0.8f;
        const float SecondsToBackOut = 1.1f;
        const float SlowerIsStuck = Surroundings.SlowerIsStanding;
        const float SlowerIsPushing = Surroundings.SlowerIsPushing;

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

        // m along the road where the walls beneath a Roof keep it from the road.
        const float MetresToSeeWall = 10f;
        const float MetresPastExit = 3f;
        // Where it gets back onto the road before the entrance.
        const int MetresBeforeEntrance = 14;
        // Where it is past the walls. Farther beyond the exit, because it goes on from there at full speed.
        const int MetresClearOfEntrance = 4;
        const int MetresClearOfExit = 8;
        // m that it can still get back towards the road for each m along it.
        const float SteepestWayIn = 0.4f;

        // m across the road.
        const float CloseToCrate = 1f;

        const float ShareOfSpeedBesideLine = 0.88f;

        const float SecondsOfBumping = 2.5f;
        const float MetresToBump = 9f;

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly Track track;
        readonly Race race;
        readonly RefuellingPlan refuelling;
        readonly PowerUpSense powerUpSense;
        readonly PowerUps powerUps;
        readonly Random random;
        readonly float reaction;
        readonly float secondsBetweenBumps;
        readonly int pointsToSeeCrate;
        readonly float topSpeed;
        readonly float[] speeds;
        readonly float[] speedsWithTurbo;
        readonly Surroundings surroundings;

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
        int swapsSeen;

        /// <param name="seed">Makes Bots of the same level differ a little.</param>
        /// <param name="race">If it takes part in one, so that it leaves out no part of the Track and refuels.</param>
        public Bot(Vehicle vehicle, Track track, BotLevel level, int seed, Race race = null)
        {
            this.vehicle = vehicle;
            this.track = track;
            this.race = race;
            sideToGoAround = seed % 2 == 0 ? 1f : -1f;
            body = vehicle.GetComponent<Rigidbody>();
            random = new Random(seed);
            var (pace, slowestReaction, bumping, seesCrate) = level switch
            {
                BotLevel.Easy => (0.7f, 1f, 18f, 20),
                BotLevel.Medium => (0.84f, 0.7f, 12f, 30),
                _ => (1f, 0.45f, 8f, 40)
            };
            reaction = slowestReaction * Between(0.5f, 1f);
            secondsBetweenBumps = bumping;
            secondsUntilBumping = bumping * Between(0.5f, 1.5f);
            pointsToSeeCrate = seesCrate;
            pace *= Between(0.97f, 1f);
            topSpeed = pace * vehicle.Stats.topSpeed;
            speeds = SpeedsAlong(pace, vehicle.Stats.topSpeed);
            speedsWithTurbo = SpeedsAlong(pace, vehicle.Stats.topSpeed * Vehicle.TurboSpeedFactor);
            if (race && track.RefuellingBays.Count > 0) refuelling = new RefuellingPlan(vehicle, race, random);
            surroundings = new Surroundings(body);
            powerUpSense = new PowerUpSense(vehicle, track, reaction);
            powerUps = vehicle.GetComponent<PowerUps>();
            swapsSeen = powerUps.State.Swaps;
            nearest = track.NearestPoint(body.position);
            secondsUntilLettingGo = Patience();
            // Whoever takes over a Vehicle that is already driving is awake.
            if (race && race.Clock.IsRunning) secondsSinceGreen = reaction;
        }

        /// <summary>Somebody else drives from now on. Others may have the Refuelling Bay that it was going for.</summary>
        public void HandOver() => refuelling?.CallOff();

        public VehicleInput ReadInput()
        {
            if (vehicle.IsOut) return default;
            var seconds = Time.fixedDeltaTime;
            if (swapsSeen != powerUps.State.Swaps) FindBearings();
            nearest = Follow(nearest);
            if (vehicle.IsHeld || vehicle.IsDriverless) return default;
            secondsSinceGreen += seconds;
            secondsLeftToGoAround -= seconds;
            if (secondsSinceGreen < reaction) return default;
            var wayBack = WayBack();
            if (wayBack != null) refuelling?.CallOff();
            else refuelling?.Plan(nearest, seconds);
            if (refuelling is { IsStanding: true })
            {
                secondsStuck = 0f;
                return new VehicleInput { Handbrake = true };
            }
            var isRefuelling = refuelling is { IsUnderway: true };
            if (IsBackingOut(seconds)) return new VehicleInput { Throttle = -1f, Steer = -Mathf.Sign(AngleTo(isRefuelling ? refuelling.PlaceAhead(nearest) : BesideWalls() ?? PlaceAhead(4))) };

            var input = wayBack is { } place ? DriveBackTo(place) : isRefuelling ? DriveThroughPitLane() : FollowRacingLine(seconds);
            if (LetsGo(input.Steer, seconds)) input.Throttle = -1f;
            var straight = StraightAhead();
            input.UsePowerUp = wayBack == null && !isRefuelling
                && powerUpSense.WantsToUse(powerUpSense.IsFreeForTurbo(straight), PowerUpSense.IsFreeForMagnet(straight), seconds);
            return input;
        }

        /// <summary>It has swapped places, so nothing that it was up to makes sense any more. Stays on its side of the road there.</summary>
        void FindBearings()
        {
            swapsSeen = powerUps.State.Swaps;
            refuelling?.CallOff();
            wayBackTo = null;
            nearest = track.NearestPoint(body.position);
            shift = track.LaneOf(body.position, nearest) - track.LaneOf(track.RacingLine[nearest], nearest);
            secondsStuck = secondsLeftToBackOut = secondsLeftToGoAround = 0f;
        }

        VehicleInput DriveThroughPitLane()
        {
            var speed = Mathf.Min(SpeedAhead(), refuelling.SpeedLimit());
            GetClear(ref speed);
            // Goes on from there when it is back on the road.
            shift = track.LaneOf(body.position, nearest) - track.LaneOf(track.RacingLine[nearest], nearest);
            return DriveTowards(refuelling.PlaceAhead(nearest), speed);
        }

        VehicleInput FollowRacingLine(float seconds)
        {
            var speed = SpeedAhead();
            var isBumping = Bumps(seconds, out var target);
            if (isBumping) return DriveTowards(target, speed);

            if (BesideWalls() is { } wayIn) return DriveTowards(surroundings.AroundWhatStands(wayIn), Mathf.Min(speed, SpeedOnWayBack));

            var crate = CrateAhead();
            var wanted = GiveWay(ref speed, ref crate);
            GetClear(ref speed);
            if (secondsLeftToGoAround > 0f && !seesImmovable) wanted = sideToGoAround * WidestLane - track.LaneOf(track.RacingLine[nearest], nearest);
            // The corners are tighter there.
            if (Mathf.Abs(shift) > 1f) speed *= ShareOfSpeedBesideLine;
            shift = Mathf.MoveTowards(shift, wanted, LaneChangeSpeed * seconds);
            var points = 5 + (int)(Mathf.Max(0f, vehicle.ForwardSpeed) * 0.2f);
            // The road beyond it may already lead elsewhere.
            var isClose = crate && Wrap(track.NearestPoint(crate.transform.position, nearest) - nearest) <= points;
            return DriveTowards(surroundings.AroundWhatStands(isClose ? crate.transform.position : PlaceAhead(points)), speed);
        }

        /// <summary>The Power-Up Crate that it can get next, or null if it sees none or has no room for it.</summary>
        PowerUpCrate CrateAhead()
        {
            if (!powerUpSense.HasRoom) return null;
            foreach (var crate in PowerUpCrate.All)
            {
                var points = Wrap(track.NearestPoint(crate.transform.position) - nearest);
                // Not when it is beside it already.
                if (crate.IsThere && points > 0 && points <= pointsToSeeCrate) return crate;
            }
            return null;
        }

        /// <summary>m from here on in which it could drive faster than without a Turbo. A Jump ends them, because it would fly too far.</summary>
        int StraightAhead()
        {
            var points = 0;
            while (points < speeds.Length && speedsWithTurbo[Wrap(nearest + points)] > topSpeed && !track.IsFlownOver(Wrap(nearest + points))) points++;
            return points;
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
            return DistanceTo(track.CentreLine[Wrap(best)]) < 2f * track.RoadWidth && track.IsOnLevelOf(Wrap(best), body.position) ? Wrap(best) : track.NearestPoint(body.position);
        }

        /// <summary>A place in front of the Checkpoint that it must not miss if it has got past that without passing it.</summary>
        Vector3? WayBack()
        {
            if (!race || !(race.DueCheckpointOf(vehicle) is { } due)) return null;

            var checkpoint = track.PointOf(due);
            var pointsPast = Wrap(nearest - checkpoint);
            var isPast = pointsPast >= PointsPastCheckpoint && pointsPast < track.CentreLine.Count / 2;
            // Keeps going back until it is there, instead of turning around again as soon as it comes closer.
            if (wayBackTo != due) wayBackTo = isPast ? due : (int?)null;
            if (wayBackTo == null) return null;

            var goal = Wrap(checkpoint - PointsBeforeCheckpoint);
            // From the mountain above a tunnel it has to get down first.
            if (track.RoomBeneathRoof(goal) is { } room && body.position.y > track.CentreLine[goal].y + room)
            {
                while (track.IsCovered(goal)) goal = Wrap(goal - 1);
                return track.CentreLine[Wrap(goal - MetresBeforeEntrance)];
            }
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
            surroundings.LookAround(MetresToSeeOncoming);
            foreach (var other in surroundings.Others)
            {
                var offset = surroundings.OffsetOf(other);
                if (offset.z < 0f || Mathf.Abs(offset.x) > RoomToPass) continue;
                var paceAway = Vector3.Dot(other.linearVelocity, body.rotation * Vector3.forward);
                if (paceAway > SlowerToGetClear)
                {
                    // Whoever follows it never gets back, and whoever pushes against it cannot turn around.
                    if (offset.z < TooCloseTo(other)) speed = Mathf.Min(speed, paceAway - SlowerToGetClear);
                    continue;
                }
                var awayFromIt = offset.x > 0f ? Vector3.left : Vector3.right;
                return DriveTowards(other.position + body.rotation * awayFromIt * RoomToPass, speed);
            }
            return DriveTowards(surroundings.AroundWhatStands(BesideWalls() ?? place), speed);
        }

        /// <summary>
        /// Where to drive if the walls beneath a Roof or the railings of a Pier keep the Vehicle from the road: along them to the nearer end, and from
        /// before the entrance back onto the road. Null if they do not.
        /// </summary>
        Vector3? BesideWalls()
        {
            var lane = track.LaneOf(body.position, nearest);
            var edge = track.RoadWidth / 2f;
            var beside = Mathf.Sign(lane) * (edge + Roof.WallWidth + RoomBesideWall);
            foreach (var (entrance, exit) in track.WalledOffPoints())
            {
                var metresBefore = (entrance - nearest) * Track.MetresBetweenPoints;
                if (metresBefore > MetresToSeeWall || (nearest - exit) * Track.MetresBetweenPoints > MetresPastExit) continue;
                var isBeforeEntrance = metresBefore > 0f;
                var farthestOut = isBeforeEntrance ? edge - RoomToEdge / 2f + SteepestWayIn * metresBefore : edge;
                if (Mathf.Abs(lane) <= farthestOut) continue;
                if (isBeforeEntrance) return track.CentreLine[Wrap(entrance - MetresBeforeEntrance)];
                var isEntranceNearer = nearest < (entrance + exit) / 2;
                return track.PointBeside(Wrap(isEntranceNearer ? entrance - MetresClearOfEntrance : exit + MetresClearOfExit), beside);
            }
            return BesidePitWall(lane, edge);
        }

        /// <summary>The same in front of the end of the Pit Wall, so that nobody drives through the Refuelling Bays who doesn't want to refuel.</summary>
        Vector3? BesidePitWall(float lane, float edge)
        {
            var (begin, points) = track.PitLaneStretch;
            if (points == 0) return null;
            var wall = begin + Mathf.RoundToInt(PitLane.MetresToLeadOff / Track.MetresBetweenPoints);
            var metresBefore = Wrap(wall - nearest) * Track.MetresBetweenPoints;
            var isBeside = metresBefore <= MetresToSeeWall && -lane > edge - RoomToEdge / 2f + SteepestWayIn * metresBefore;
            return isBeside ? track.CentreLine[Wrap(wall - MetresBeforeEntrance)] : (Vector3?)null;
        }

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
            surroundings.LookAround(LengthSideBySide);
            foreach (var other in surroundings.Others)
            {
                var offset = surroundings.OffsetOf(other);
                if (Mathf.Abs(offset.z) < LengthSideBySide && offset.x * side > 0f && offset.x * side < SideBySide) return true;
            }
            return false;
        }

        bool IsOnRoad(Vector3 place) => Mathf.Abs(track.LaneOf(place, track.NearestPoint(place, nearest))) < track.RoadWidth / 2f;

        float Patience() => Between(0.5f, 1.5f);

        /// <summary>Now and then it goes for a Vehicle close in front of it.</summary>
        bool Bumps(float seconds, out Vector3 target)
        {
            target = default;
            secondsUntilBumping -= seconds;
            if (secondsUntilBumping > 0f) return false;
            if (secondsUntilBumping < -SecondsOfBumping) secondsUntilBumping = secondsBetweenBumps * Between(0.5f, 1.5f);

            surroundings.LookAround(MetresToBump);
            foreach (var other in surroundings.Others)
            {
                var offset = surroundings.OffsetOf(other);
                if (offset.z < 0.5f || !other.GetComponent<Vehicle>() || !IsOnRoad(other.position)) continue;
                target = other.position + other.linearVelocity * 0.2f;
                return true;
            }
            return false;
        }

        /// <summary>How far beside the Racing Line there is room. Slows down if there is none.</summary>
        /// <param name="crate">Where it would like to go. None afterwards if something is in the way there.</param>
        float GiveWay(ref float speed, ref PowerUpCrate crate)
        {
            var pointOfCrate = crate ? track.NearestPoint(crate.transform.position) : nearest;
            var laneOfCrate = crate ? track.LaneOf(crate.transform.position, pointOfCrate) : 0f;
            var pace = Mathf.Max(0f, vehicle.ForwardSpeed);
            var reach = LeastDistanceToKeep + pace * SecondsToLookAhead;
            surroundings.LookAround(reach);
            var line = track.LaneOf(track.RacingLine[nearest], nearest);
            var blocked = new List<InTheWay>();
            foreach (var other in surroundings.Others)
            {
                // Those are foreseen.
                if (other.TryGetComponent<TimedObstacle>(out var timed) && timed is not MovingObstacle) continue;
                var isLoose = (bool)other.GetComponent<LooseObstacle>();
                // There is time enough to steer around it after that.
                if (crate && isLoose && IsBeyond(other.position, pointOfCrate)) continue;
                var point = track.NearestPoint(other.position, nearest);
                var metres = Vector3.Dot(other.position - body.position, track.ForwardAt(nearest));
                var othersPace = Vector3.Dot(other.linearVelocity, track.ForwardAt(point));
                var longer = TooCloseTo(other) - TooClose;
                var isInTheWay = metres > -2f - longer && metres < LeastDistanceToKeep + longer + Mathf.Max(0f, pace - othersPace) * LongestLookAhead;
                if (isInTheWay && track.IsOnLevelOf(point, other.position) && Vector3.Distance(track.CentreLine[point], other.position) < track.RoadWidth)
                    blocked.Add(new InTheWay
                    {
                        Lane = other.TryGetComponent<MovingObstacle>(out var moving) ? moving.LaneIn(SecondsTo(metres, othersPace), point) : track.LaneOf(other.position, point),
                        Metres = metres,
                        Pace = othersPace,
                        IsLoose = isLoose,
                        IsImmovable = other.isKinematic
                    });
            }
            ForeseeSudden(blocked, pace);
            seesImmovable = blocked.Exists(other => other.IsImmovable);

            float SecondsTo(float metres, float othersPace) => Mathf.Clamp(metres / Mathf.Max(1f, pace - othersPace), 0f, LongestLookAhead);

            if (blocked.Count == 0) return crate ? laneOfCrate - track.LaneOf(track.RacingLine[pointOfCrate], pointOfCrate) : 0f;

            var here = track.LaneOf(body.position, nearest);
            var goal = crate ? laneOfCrate : line;
            var free = FreeLane(blocked, goal);
            if (free is { } lane)
            {
                if (Mathf.Abs(lane - laneOfCrate) > CloseToCrate) crate = null;
                return lane - line;
            }
            crate = null;
            // Better to push something loose away than to wait behind it.
            blocked.RemoveAll(other => other.IsLoose);
            if (FreeLane(blocked, line) is { } laneOverLoose) return laneOverLoose - line;

            foreach (var other in blocked)
                if (other.Metres > 0f && Mathf.Abs(other.Lane - here) < RoomToPass + other.Wider) speed = Mathf.Min(speed, Mathf.Max(2f, other.Pace));
            return shift;
        }

        /// <summary>
        /// Notes the lanes where a cannonball or the arm of a kraken will be when it gets there itself. They come from beside
        /// the road or from below it and are gone again soon, so that it means little where they are now.
        /// </summary>
        void ForeseeSudden(List<InTheWay> blocked, float pace)
        {
            if (!race) return;
            foreach (var timed in race.TimedObstacles)
            {
                if (!timed || timed is MovingObstacle) continue;
                for (var seconds = 0f; seconds <= LongestLookAhead; seconds += SecondsBetweenLooks)
                {
                    if (!timed.CanBeHitIn(seconds)) continue;
                    var metres = pace * seconds;
                    var point = Wrap(nearest + Mathf.RoundToInt(metres));
                    var pose = timed.PoseIn(seconds);
                    var (place, forward) = (pose.position, track.ForwardAt(point));
                    var offset = place - track.CentreLine[point];
                    var ahead = Vector3.Dot(offset, forward);
                    if (Mathf.Abs(ahead) > LeastDistanceToKeep || Mathf.Abs(offset.y) > HeightToPassBelow) continue;
                    var lane = track.LaneOf(place, point);
                    // The arm lies askew at first.
                    var turned = Vector3.Angle(pose.rotation * Vector3.forward, forward) * Mathf.Deg2Rad;
                    var half = (timed.Width * Mathf.Abs(Mathf.Cos(turned)) + timed.Length * Mathf.Sin(turned)) / 2f;
                    var wider = Mathf.Max(0f, half - Surroundings.HalfOfUsual);
                    if (Mathf.Abs(lane) < track.RoadWidth / 2f + RoomToPass + wider) blocked.Add(new InTheWay { Lane = lane, Wider = wider, Metres = metres + ahead, IsImmovable = true });
                }
            }
        }

        bool IsBeyond(Vector3 place, int point) => Vector3.Dot(place - track.CentreLine[point], track.ForwardAt(point)) > 0f;

        /// <summary>
        /// Brakes in time for what is slower and right in front of it, and then falls back a little. Whoever pushes against
        /// something that drives on cannot turn aside any more, and several Vehicles in a row push each other straight
        /// off the road.
        /// </summary>
        void GetClear(ref float speed)
        {
            surroundings.LookAround(MetresToBrake);
            foreach (var other in surroundings.Others)
            {
                var offset = surroundings.OffsetOf(other);
                if (offset.z < 0f || Mathf.Abs(offset.x) > WidthToGetClear || other.GetComponent<LooseObstacle>()) continue;

                var pace = Mathf.Max(0f, Vector3.Dot(other.linearVelocity, body.rotation * Vector3.forward));
                var metresLeft = offset.z - TooCloseTo(other);
                if (metresLeft < 0f && pace > SlowerToGetClear) speed = Mathf.Min(speed, pace - SlowerToGetClear);
                else speed = Mathf.Min(speed, Mathf.Max(SlowestToTurnAside, Mathf.Sqrt(pace * pace + 2f * BrakingDeceleration * Mathf.Max(0f, metresLeft))));
            }
        }

        /// <summary>The one that is the shortest detour, or null if all are blocked.</summary>
        /// <param name="goal">The lane that it would take if nothing were in the way.</param>
        float? FreeLane(List<InTheWay> blocked, float goal)
        {
            var here = track.LaneOf(body.position, nearest);
            float? best = null;
            var cost = float.MaxValue;
            for (var lane = -WidestLane; lane <= WidestLane; lane += WidestLane / 6f)
            {
                var isFree = true;
                foreach (var other in blocked) isFree &= Mathf.Abs(other.Lane - lane) >= (other.IsLoose ? RoomToPassLoose : RoomToPass) + other.Wider;
                var detour = Mathf.Abs(lane - goal) + 0.5f * Mathf.Abs(lane - here);
                if (!isFree || detour >= cost) continue;
                (best, cost) = (lane, detour);
            }
            return best;
        }

        /// <summary>m between the middles, more for something long such as a tram.</summary>
        static float TooCloseTo(Rigidbody other) => TooClose + TimedObstacle.ReachBeyondVehicle(other);

        /// <summary>m from the middle of the road, as far out as it drives on purpose.</summary>
        float WidestLane => track.RoadWidth / 2f - RoomToEdge;

        /// <summary>On the Racing Line, or beside it while something is in the way.</summary>
        Vector3 PlaceAhead(int points)
        {
            var point = Wrap(nearest + points);
            return track.PointBeside(point, Mathf.Clamp(track.LaneOf(track.RacingLine[point], point) + shift, -WidestLane, WidestLane));
        }

        float SpeedAhead() => (powerUpSense.IsRushing ? speedsWithTurbo : speeds)[Wrap(nearest + 1)];

        /// <summary>How fast it takes each point of the Racing Line, braking early enough for the corners.</summary>
        /// <param name="fastest">m/s that the Vehicle can do on a straight.</param>
        float[] SpeedsAlong(float pace, float fastest)
        {
            var line = track.RacingLine;
            var along = new float[line.Count];
            for (var i = 0; i < along.Length; i++)
            {
                var before = Vector3.ProjectOnPlane(line[i] - line[Wrap(i - PointsAcrossBend)], Vector3.up);
                var after = Vector3.ProjectOnPlane(line[Wrap(i + PointsAcrossBend)] - line[i], Vector3.up);
                var bend = Vector3.Angle(before, after) * Mathf.Deg2Rad / ((before.magnitude + after.magnitude) / 2f);
                var holdable = Mathf.Sqrt(vehicle.Stats.grip * track.Grip * SafeShareOfGrip / Mathf.Max(bend, 0.001f));
                along[i] = pace * Mathf.Clamp(holdable, SlowestCorner, fastest);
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
            /// <summary>m that it reaches further to the side than a Vehicle.</summary>
            public float Wider;
            /// <summary>m/s along the road.</summary>
            public float Pace;
            public bool IsLoose;
            /// <summary>Does not give way, whether it stands or drives.</summary>
            public bool IsImmovable;
        }
    }
}
