using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows a Highlight from close by, just above the ground. Looks for a place from where nothing hides what matters, and
    /// follows it from there. Gives the camera back as it was.
    /// </summary>
    sealed class HighlightCamera
    {
        const int Directions = 16;

        // m from what matters, and above the ground there.
        static readonly float[] Distances = { 7f, 9.5f, 13f, 18f };
        static readonly float[] DistancesToGoal = { 13f, 16f, 20f };
        static readonly float[] DistancesToSeat = { 13f, 18f, 24f };
        static readonly float[] Heights = { 1.4f, 2.6f, 4.5f, 8f };

        // m
        const float NearPlane = 0.3f;
        const float RoomAroundCamera = 0.8f;
        const float RoomToVehicles = 4.5f;
        const float RoomToObstacles = 2.5f;
        const float RadiusOfVehicle = 1.7f;
        const float RoomBeside = 2.4f;
        const float RoomBesideBall = 4f;

        const float NarrowestView = 17f;
        const float WidestView = 58f;

        // From the way that the Vehicle drives, so that it comes closer and is seen from the side as well.
        const float BestAngle = 50f;

        // Seconds over which its movement is evened out, to both sides.
        const float SecondsToEvenOut = 0.22f;

        // m that it moves meanwhile.
        const float Drift = 0.8f;

        const int Samples = 9;

        // m/s. Whatever was faster has jumped, for example to the kick-off, and the camera stays where it was.
        const float FastestMove = 90f;
        const float FarthestShake = 1.5f;

        // m to both sides of what matters. That much should be free as well.
        const float RoomInPicture = 1.6f;

        // m to the edge of an Arena, inside of it.
        const float RoomToEdge = 1.2f;

        // Degrees from the way out of a Goal, from where one sees into it.
        const float WidestIntoGoal = 50f;

        readonly Camera view;
        readonly HighlightSurroundings surroundings;
        readonly Arena arena;
        (Pose place, float near, float field)? before;
        Shot[] shots;
        float room;
        Vector3 eye;
        Vector3 drift;

        public HighlightCamera(Camera view, HighlightSurroundings surroundings, Venue venue)
        {
            (this.view, this.surroundings) = (view, surroundings);
            arena = venue as Arena;
        }

        /// <summary>Whatever else moves the camera finds it as it has left it. To be called before that, in every frame.</summary>
        public void PutBack()
        {
            if (!view || before is not var (place, near, field)) return;
            view.transform.SetPositionAndRotation(place.position, place.rotation);
            (view.nearClipPlane, view.fieldOfView) = (near, field);
            before = null;
        }

        /// <summary>Finds the best place for a moment.</summary>
        /// <returns>When it should begin. A little earlier than usual if what matters is somewhere else before the end.</returns>
        public float Prepare(Highlight highlight, HighlightFrame[] moment)
        {
            var begin = highlight.Seconds - HighlightRules.SecondsBefore(highlight.Kind);
            room = highlight.Kind == HighlightKind.Goal ? RoomBesideBall : RoomBeside;
            shots = moment.Select(frame => ShotOf(highlight, moment, frame)).ToArray();
            var end = StayAtJumps(NearestTo(highlight.Seconds));
            var length = HighlightRules.SecondsBefore(highlight.Kind) + HighlightRules.SecondsAfter(highlight.Kind);
            begin = Mathf.Max(moment[0].Seconds + SecondsToEvenOut, Mathf.Min(begin, end - length));
            var seen = Enumerable.Range(0, moment.Length).Where(i => moment[i].Seconds >= begin - SecondsToEvenOut && moment[i].Seconds <= begin + length).ToArray();
            moment = seen.Select(i => moment[i]).ToArray();
            shots = EvenOut(seen.Select(i => shots[i]).ToArray());
            var middle = shots[NearestTo(highlight.Seconds)].Middle;
            var way = Vector3.ProjectOnPlane(shots[shots.Length - 1].Middle - shots[0].Middle, Vector3.up);
            var heading = way.magnitude > 1f ? Quaternion.LookRotation(way) : Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
            if (highlight.Kind == HighlightKind.Goal && arena) heading = Quaternion.LookRotation(Vector3.right * Mathf.Sign(arena.Middle.x - highlight.Place.x));
            var best = float.PositiveInfinity;
            for (var direction = 0; direction < Directions; direction++)
                foreach (var distance in highlight.Kind switch { HighlightKind.Goal => DistancesToGoal, HighlightKind.EjectorSeat => DistancesToSeat, _ => Distances })
                    foreach (var height in Heights)
                    {
                        var angle = direction * 360f / Directions;
                        var place = middle + heading * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                        if (Ground.At(place) is { } ground) place.y = ground.point.y;
                        place.y = Mathf.Max(place.y + height, middle.y - 1f);
                        var cost = Mathf.Abs(Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) - BestAngle) / 180f + 0.05f * distance + 0.12f * height;
                        if (highlight.Kind == HighlightKind.Goal && Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) > WidestIntoGoal) cost += 5f;
                        if (cost >= best) continue;
                        cost += CostOf(place, moment, highlight.Kind);
                        if (cost >= best) continue;
                        (best, eye) = (cost, place);
                    }
            drift = Vector3.Cross(Vector3.up, middle - eye).normalized * Drift;
            return begin;
        }

        /// <summary>Moves the camera to where it is at a time.</summary>
        public void Follow(float seconds)
        {
            before ??= (new Pose(view.transform.position, view.transform.rotation), view.nearClipPlane, view.fieldOfView);
            view.nearClipPlane = NearPlane;
            var next = Mathf.Clamp(System.Array.FindIndex(shots, shot => shot.Seconds >= seconds), 0, shots.Length - 1);
            if (seconds > shots[shots.Length - 1].Seconds) next = shots.Length - 1;
            var (from, to) = (shots[Mathf.Max(0, next - 1)], shots[next]);
            var share = from.Seconds == to.Seconds ? 1f : Mathf.InverseLerp(from.Seconds, to.Seconds, seconds);
            var passed = Mathf.InverseLerp(shots[0].Seconds, shots[shots.Length - 1].Seconds, seconds);
            var place = eye + drift * (passed - 0.5f);
            var way = Vector3.Lerp(from.Middle, to.Middle, share) - place;
            view.transform.SetPositionAndRotation(place, Quaternion.LookRotation(way));
            var size = Mathf.Lerp(from.Extent, to.Extent, share) + room;
            view.fieldOfView = FieldFor(size, way.magnitude);
        }

        /// <summary>What has jumped away before or after a moment is not followed.</summary>
        /// <returns>When it has jumped away afterwards. Infinite if it has not.</returns>
        float StayAtJumps(int middle)
        {
            var end = float.PositiveInfinity;
            foreach (var way in new[] { -1, 1 })
                for (var i = middle + way; i >= 0 && i < shots.Length; i += way)
                {
                    if (!HasJumped(shots[i - way], shots[i])) continue;
                    if (way > 0) end = shots[i - way].Seconds;
                    for (var stay = shots[i - way]; i >= 0 && i < shots.Length; i += way) (shots[i].Middle, shots[i].Extent, shots[i].Points) = (stay.Middle, stay.Extent, stay.Points);
                }
            return end;
        }

        static bool HasJumped(Shot shot, Shot other)
        {
            var farthest = FarthestShake + FastestMove * Mathf.Abs(shot.Seconds - other.Seconds);
            return Vector3.Distance(shot.Place, other.Place) > farthest || Vector3.Distance(shot.Driver, other.Driver) > farthest;
        }

        int NearestTo(float seconds)
        {
            var nearest = 0;
            for (var i = 1; i < shots.Length; i++)
                if (Mathf.Abs(shots[i].Seconds - seconds) < Mathf.Abs(shots[nearest].Seconds - seconds)) nearest = i;
            return nearest;
        }

        static float FieldFor(float size, float distance) => Mathf.Clamp(2f * Mathf.Atan(size / distance) * Mathf.Rad2Deg, NarrowestView, WidestView);

        /// <summary>What has to be seen in a frame.</summary>
        static Shot ShotOf(Highlight highlight, HighlightFrame[] moment, HighlightFrame frame)
        {
            var points = new List<Vector3>();
            var vehicle = VehicleOf(highlight, moment);
            var (place, driver) = (Vector3.zero, Vector3.zero);
            foreach (var recorded in frame.Vehicles)
            {
                if (recorded.Vehicle != vehicle) continue;
                if (!recorded.IsOut || highlight.Kind != HighlightKind.EjectorSeat) points.Add(recorded.Place);
                points.Add(recorded.Driver);
                (place, driver) = (recorded.Place, recorded.Driver);
            }
            if (highlight.Kind == HighlightKind.Goal && frame.Ball is { } ball)
            {
                points = new List<Vector3> { ball.middle, Vector3.Lerp(ball.middle, PlaceOf(highlight), 0.5f) };
                place = driver = ball.middle;
            }
            if (points.Count == 0) points.Add(PlaceOf(highlight));
            var middle = points.Aggregate((sum, point) => sum + point) / points.Count;
            return new Shot { Seconds = frame.Seconds, Middle = middle, Extent = points.Max(point => Vector3.Distance(point, middle)), Points = points.ToArray(), Place = place, Driver = driver };
        }

        static Vector3 PlaceOf(Highlight highlight) => new Vector3(highlight.Place.x, highlight.Place.y, highlight.Place.z);

        /// <summary>The one that it has happened to.</summary>
        static Vehicle VehicleOf(Highlight highlight, HighlightFrame[] moment)
        {
            var then = moment.OrderBy(frame => Mathf.Abs(frame.Seconds - highlight.Seconds)).First();
            return then.Vehicles.OrderBy(recorded => Vector3.Distance(recorded.Place, PlaceOf(highlight))).FirstOrDefault().Vehicle;
        }

        static Shot[] EvenOut(Shot[] shots) => shots.Select(shot =>
        {
            // The same to both sides, so that it stays in the middle also at the beginning and at the end.
            var reach = Mathf.Min(SecondsToEvenOut, shot.Seconds - shots[0].Seconds, shots[^1].Seconds - shot.Seconds) + 0.001f;
            var around = shots.Where(other => Mathf.Abs(other.Seconds - shot.Seconds) <= reach).ToArray();
            shot.Middle = around.Aggregate(Vector3.zero, (sum, other) => sum + other.Middle) / around.Length;
            shot.Extent = around.Average(other => other.Extent);
            return shot;
        }).ToArray();

        /// <summary>The more that something is in the way, the worse is a place.</summary>
        float CostOf(Vector3 place, HighlightFrame[] moment, HighlightKind kind)
        {
            if (arena && arena.RoomAt(place) < RoomToEdge || !surroundings.IsRoomAt(place, RoomAroundCamera)) return 100f;
            var cost = 0f;
            for (var sample = 0; sample < Samples; sample++)
            {
                var i = Mathf.RoundToInt(sample * (shots.Length - 1f) / (Samples - 1f));
                var way = shots[i].Middle - place;
                var aside = Vector3.Cross(Vector3.up, way).normalized * RoomInPicture;
                var half = FieldFor(shots[i].Extent + room, way.magnitude) / 2f;
                // Otherwise it is what matters.
                var ball = kind == HighlightKind.Goal ? null : moment[i].Ball;
                foreach (var point in shots[i].Points)
                {
                    if (IsHidden(place, point, moment[i]) || ball is var (ballMiddle, ballRadius) && IsBetween(place, point, ballMiddle, ballRadius)) cost += 10f / Samples / shots[i].Points.Length;
                    if (Vector3.Angle(way, point - place) > half) cost += 5f / Samples / shots[i].Points.Length;
                    if (surroundings.IsHidden(place, point + aside)) cost += 2f / Samples / shots[i].Points.Length;
                    if (surroundings.IsHidden(place, point - aside)) cost += 2f / Samples / shots[i].Points.Length;
                }
                foreach (var vehicle in moment[i].Vehicles)
                    if (!vehicle.IsOut && Vector3.Distance(vehicle.Place, place) < RoomToVehicles) cost += 3f;
                foreach (var (middle, radius) in moment[i].Obstacles)
                    if (Vector3.Distance(middle, place) < radius + RoomToObstacles) cost += 3f;
            }
            return cost;
        }

        bool IsHidden(Vector3 from, Vector3 to, HighlightFrame frame)
        {
            if (surroundings.IsHidden(from, to)) return true;
            foreach (var (middle, radius) in frame.Obstacles)
                if (IsBetween(from, to, middle, radius)) return true;
            foreach (var vehicle in frame.Vehicles)
            {
                if (vehicle.IsOut || Vector3.Distance(vehicle.Place, to) < 2f * RadiusOfVehicle) continue;
                if (IsBetween(from, to, vehicle.Place, RadiusOfVehicle * vehicle.Size)) return true;
            }
            return false;
        }

        static bool IsBetween(Vector3 from, Vector3 to, Vector3 middle, float radius)
        {
            var way = to - from;
            var along = Mathf.Clamp(Vector3.Dot(middle - from, way.normalized), 0f, way.magnitude);
            return Vector3.Distance(from + way.normalized * along, middle) < radius;
        }

        struct Shot
        {
            public float Seconds;

            /// <summary>What the camera looks at.</summary>
            public Vector3 Middle;

            /// <summary>m from there to the farthest that has to be seen.</summary>
            public float Extent;

            public Vector3[] Points;

            /// <summary>Of the Vehicle and its Driver, or both times that of the Ball.</summary>
            public Vector3 Place, Driver;
        }
    }
}
