using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Bumpolino.Simulation
{
    /// <summary>Decides for a Bot when to refuel, and leads it through the Pit Lane to a free Refuelling Bay and back to the road.</summary>
    sealed class RefuellingPlan
    {
        // m before the Pit Lane begins.
        const int MetresToDecide = 50;
        const int MetresToPullOver = 25;

        const float RoomToEdge = 1.5f;

        const float MetresToTurnIn = 5.5f;
        const float CloseEnough = 0.8f;
        const int PointsAhead = 6;

        // m/s and m/s²
        const float SpeedInside = 10f;
        const float SpeedOnWayOut = 13f;
        const float SlowerIsStanding = 2f;

        // m around it in which others go first when it wants to leave its bay, and for how many s at the most.
        const float RoomAhead = 6f;
        const float RoomBehind = 9f;
        const float Patience = 4f;

        // m before the wall and m beside the road.
        const float RoomToGetAroundWall = 8f;
        const float BesideRoad = 1f;

        // m past its bay.
        const float TooFar = 2f;
        const float Braking = 14f;
        const float BrakingIntoBay = 9f;

        // For detours, and for the way that is longer than the Racing Line.
        const float ShareInReserve = 0.03f;
        const float LapsUntilNextTime = 1.12f;
        const float ShareOfStopsAsSoonAsPossible = 0.6f;

        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly Race race;
        readonly Track track;
        readonly Random random;
        readonly IReadOnlyList<Pose> bays;
        readonly int beginning;
        readonly int length;

        int? bay;
        bool hasDecided;
        bool isDone;
        bool isLeaving;
        float metres;
        float secondsWaited;

        public RefuellingPlan(Vehicle vehicle, Race race, Random random)
        {
            this.vehicle = vehicle;
            this.race = race;
            this.random = random;
            track = race.Track;
            body = vehicle.GetComponent<Rigidbody>();
            bays = track.RefuellingBays;
            (beginning, length) = track.PitLaneStretch;
        }

        /// <summary>From shortly before the Pit Lane until it is back on the road.</summary>
        public bool IsUnderway { get; private set; }

        /// <summary>Stands in its bay and is not to move yet.</summary>
        public bool IsStanding { get; private set; }

        /// <param name="nearest">The point of the centre line where the Vehicle is.</param>
        public void Plan(int nearest, float seconds)
        {
            metres = MetresPast(nearest);
            var isBefore = metres < -MetresToPullOver && metres > -MetresToDecide;
            if (isBefore && !hasDecided) IsUnderway = IsTimeToRefuel();
            hasDecided = isBefore;
            if (!IsUnderway && WasPushedInside())
            {
                IsUnderway = true;
                isDone = !IsTimeToRefuel();
            }
            if (!IsUnderway) return;

            if (metres < -MetresToDecide || metres > length || IsBesideWallOnRoad())
            {
                CallOff();
                return;
            }
            if (!isDone && (bay == null || IsTaken(bay.Value) || HasMissedBay())) ChooseBay();
            isDone |= bay == null || HasEnough();
            var isInBay = bay is { } own && track.IsInRefuellingBay(own, body.position) && MetresPast(bays[own]) - metres < CloseEnough;
            IsStanding = isInBay && !isLeaving && (!isDone || LetsOthersGo(seconds));
            isLeaving |= isDone && !IsStanding;
        }

        /// <summary>Goes on without having refuelled, or after it.</summary>
        public void CallOff()
        {
            IsUnderway = IsStanding = isDone = isLeaving = false;
            secondsWaited = 0f;
            Release();
        }

        public Vector3 PlaceAhead(int nearest)
        {
            var point = (nearest + PointsAhead) % track.CentreLine.Count;
            return track.PointBeside(point, LaneAt(point));
        }

        /// <summary>m/s at the most.</summary>
        public float SpeedLimit()
        {
            if (metres < 0f) return Mathf.Sqrt(SpeedInside * SpeedInside + 2f * Braking * -metres);
            if (isDone) return SpeedOnWayOut;
            var left = Mathf.Max(0f, MetresPast(bays[bay.Value]) - metres);
            return Mathf.Clamp(Mathf.Sqrt(2f * BrakingIntoBay * left), 1f, SpeedInside);
        }

        /// <summary>
        /// When the fuel lasts neither up to the finish nor until it comes past again. Or earlier, if one stop is
        /// enough then, so that not all Bots come in the same lap.
        /// </summary>
        bool IsTimeToRefuel()
        {
            var fuel = race.MetresOfFuel(vehicle);
            var needed = race.MetresToFinish(vehicle) * (1f + ShareInReserve);
            if (fuel >= needed) return false;
            if (fuel < track.Length * LapsUntilNextTime) return true;
            var neededAfterStop = needed - (length / 2f - metres);
            return neededAfterStop <= race.Configuration.MetresPerTank && random.NextDouble() < ShareOfStopsAsSoonAsPossible;
        }

        bool HasEnough()
        {
            var fuel = race.MetresOfFuel(vehicle);
            return fuel >= race.Configuration.MetresPerTank * 0.999f || fuel >= race.MetresToFinish(vehicle) * (1f + 2f * ShareInReserve);
        }

        /// <summary>Between the walls or right before them, where the straight way back to the Racing Line leads into a wall.</summary>
        bool WasPushedInside() => metres > PitLane.MetresToLeadOff - RoomToGetAroundWall && metres < length - PitLane.MetresToLeadOff
            && track.IsInPitLane(body.position) && Lane < -track.RoadWidth / 2f - BesideRoad;

        /// <summary>There is no way in any more.</summary>
        bool IsBesideWallOnRoad() => metres > PitLane.MetresToLeadOff && metres < length - PitLane.MetresToLeadOff && Lane > -track.RoadWidth / 2f;

        /// <summary>m from the middle of the road.</summary>
        float Lane => track.LaneOf(body.position, track.NearestPoint(body.position));

        bool HasMissedBay() => metres > MetresPast(bays[bay.Value]) + TooFar && !track.IsInRefuellingBay(bay.Value, body.position);

        /// <summary>Two that pull out at the same time would get stuck side by side.</summary>
        bool LetsOthersGo(float seconds)
        {
            secondsWaited += seconds;
            if (secondsWaited > Patience) return false;
            foreach (var other in race.ClaimedBays.Values)
                if (other != this && !other.IsStanding && other.metres > metres - RoomBehind && other.metres < metres + RoomAhead) return true;
            return false;
        }

        /// <summary>The free one that is furthest ahead, so that it doesn't block the way to the others.</summary>
        void ChooseBay()
        {
            Release();
            // It may have taken over a Vehicle that is already refuelling.
            for (var i = 0; i < bays.Count && bay == null; i++)
                if (track.IsInRefuellingBay(i, body.position) && !race.ClaimedBays.ContainsKey(i)) bay = i;
            var isInOne = bay != null;
            var furthest = metres + MetresToTurnIn;
            for (var i = 0; i < bays.Count && !isInOne; i++)
            {
                var ahead = MetresPast(bays[i]);
                if (ahead <= furthest || race.ClaimedBays.ContainsKey(i) || IsTaken(i)) continue;
                (bay, furthest) = (i, ahead);
            }
            if (bay is { } found) race.ClaimedBays[found] = this;
        }

        void Release()
        {
            if (bay is { } claimed) race.ClaimedBays.Remove(claimed);
            bay = null;
        }

        /// <summary>Whether somebody else stands in it, like a Player. Others only pass through on their way out.</summary>
        bool IsTaken(int number)
        {
            if (track.IsInRefuellingBay(number, body.position)) return false;
            foreach (var other in race.Standings)
                if (other != vehicle && Mathf.Abs(other.ForwardSpeed) < SlowerIsStanding && track.IsInRefuellingBay(number, other.transform.position)) return true;
            return false;
        }

        /// <summary>m from the middle of the road, from the Racing Line to the bay and back to the road.</summary>
        float LaneAt(int point)
        {
            var there = MetresPast(point);
            var side = RoomToEdge - track.RoadWidth / 2f;
            var line = track.LaneOf(track.RacingLine[point], point);
            var lane = Mathf.Lerp(line, side, Mathf.InverseLerp(-MetresToPullOver, 0f, there));
            lane = Mathf.Lerp(lane, track.WayThroughPitLane, Mathf.InverseLerp(0f, PitLane.MetresToLeadOff, there));
            lane = Mathf.Lerp(lane, side, Mathf.InverseLerp(length - PitLane.MetresToLeadOff, length, there));
            if (!(bay is { } chosen)) return lane;

            var middle = MetresPast(bays[chosen]);
            var laneOfBay = track.LaneOf(bays[chosen].position, track.NearestPoint(bays[chosen].position));
            // Straight ahead in the bay until it is done, whatever lies behind it.
            var share = there < middle ? Mathf.InverseLerp(middle - MetresToTurnIn, middle - 1f, there) : isDone ? 1f - Mathf.InverseLerp(middle, middle + MetresToTurnIn, there) : 1f;
            return Mathf.Lerp(lane, laneOfBay, share);
        }

        float MetresPast(Pose place) => MetresPast(track.NearestPoint(place.position));

        /// <summary>m from the beginning of the Pit Lane, negative before it.</summary>
        float MetresPast(int point)
        {
            var count = track.CentreLine.Count;
            var points = (point - beginning + count) % count;
            return points < count / 2 ? points : points - count;
        }
    }
}
