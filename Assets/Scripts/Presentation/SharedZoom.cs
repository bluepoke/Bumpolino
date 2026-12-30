using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Follows all Players on this PC and shows each of them as much of the road ahead as they need to find their way.
    /// Looks across the Track at a flat angle, swings to the side that the road leads to, and rises towards the Full
    /// Track View when the Players are far apart. In an Arena it shows what is all around each of them and does not swing. Those who
    /// are out of a Knockout no longer count, and when none is left, it follows their Balloons, which are in front of others who are still in. In a Half of the Split Screen it follows only the Player there.
    /// In Autoball the Shared Zoom always shows the Ball as well.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SharedZoom : MonoBehaviour
    {
        const float LeastDeltaTime = 1e-5f;
        const int MetresShownBehind = 5;

        // m from the middle of a Vehicle to its corners.
        const float VehicleRadius = 2.4f;

        const float DegreesBetweenViews = 30f;

        // m/s along the road. Whoever drives back sees what lies that way, but not whoever only spins or rolls back a little.
        const float SpeedToLookBack = 3f;
        const float SpeedToLookAhead = 1f;

        // After a Swap.
        const float SecondsToGetToOtherPlace = 0.6f;

        // For how long it still follows somebody who is thrown out of a Knockout, so that the ejector seat can be seen.
        const float SecondsToWatchOut = 2f;

        // To those of others, which can be far away.
        const float SecondsToGetToOthers = 1.5f;

        [SerializeField, Tooltip("None in an Arena")] Track track;
        [SerializeField, Tooltip("None on a Track")] Arena arena;
        [SerializeField, Tooltip("Only for Autoball")] Autoball autoball;
        [SerializeField] LocalPlayers players;
        [SerializeField, Min(0f), Tooltip("How far ahead a Player sees, in seconds at the current speed")] float secondsAhead = 2.2f;
        [SerializeField, Min(0f), Tooltip("m of road ahead that are visible at the least")] float leastAhead = 46f;
        [SerializeField, Min(0f), Tooltip("m that are visible all around each Player in an Arena")] float metresAround = 24f;
        [SerializeField, Range(20f, 90f), Tooltip("Degrees that the camera looks down as long as the Players are close together")] float flatAngle = 42f;
        [SerializeField, Range(20f, 90f), Tooltip("Degrees that the camera looks down in the Full Track View")] float steepAngle = 62f;
        [SerializeField, Min(0f), Tooltip("m from the middle between the Players up to which the camera stays flat")] float closeTogether = 24f;
        [SerializeField, Min(0f), Tooltip("m from the middle between the Players from which on it is as steep as it gets")] float farApart = 78f;
        [SerializeField, Range(0f, 90f), Tooltip("Degrees that the camera swings to each side at the most")] float swing = 35f;
        [SerializeField, Range(0.5f, 1f), Tooltip("Share of the screen that the visible part may fill")] float shareOfScreen = 0.88f;
        [SerializeField, Min(10f), Tooltip("m between camera and Vehicles at the least")] float nearLimit = 44f;
        [SerializeField, Min(0f), Tooltip("Seconds the camera takes to catch up")] float smoothTime = 0.4f;
        [SerializeField, Min(0f), Tooltip("Seconds the camera takes to turn")] float smoothTimeOfTurning = 0.9f;

        readonly Dictionary<Vehicle, (int nearest, bool looksBack)> places = new Dictionary<Vehicle, (int, bool)>();
        readonly Dictionary<Vehicle, Jump> jumps = new Dictionary<Vehicle, Jump>();
        readonly List<Vector3> visibleRoad = new List<Vector3>();
        readonly List<(Vector3 place, Vector3 velocity, float radius)> always = new List<(Vector3, Vector3, float)>();
        Camera view;
        Vehicle[] onlyOne;
        IReadOnlyList<Vehicle> followed = new Vehicle[0];
        float secondsWithOthers;
        bool hasStarted;

        // The camera turns around the middle between the Players, and keeps its place as seen from there.
        Vector3 middle, middleVelocity;
        Vector3 offset, offsetVelocity;
        float down, downVelocity;
        float aside, asideVelocity;

        /// <summary>The one whom it follows in a Half of the Split Screen, where it begins afresh. Null to follow all on this PC.</summary>
        public Vehicle Only
        {
            get => onlyOne?[0];
            set
            {
                if (value == Only) return;
                onlyOne = value ? new[] { value } : null;
                hasStarted = false;
            }
        }

        /// <summary>The Vehicles of the Players whom it follows, or those that their Balloons hover in front of.</summary>
        public IReadOnlyList<Vehicle> Followed
        {
            get
            {
                var own = Own;
                if (!own.Any(IsGone)) return own;
                return own.All(IsGone) ? BelowBalloons(own) : own.Where(vehicle => !IsGone(vehicle)).ToArray();
            }
        }

        IReadOnlyList<Vehicle> Own => onlyOne ?? players.Vehicles;

        /// <summary>All who are still in if there are no Balloons.</summary>
        Vehicle[] BelowBalloons(IReadOnlyList<Vehicle> own)
        {
            var below = own.Select(vehicle => vehicle.GetComponent<Balloon>().Above).Where(vehicle => vehicle).Distinct().ToArray();
            return below.Length > 0 ? below : players.Contest.StillIn.ToArray();
        }

        static bool IsGone(Vehicle vehicle) => vehicle.SecondsOut > SecondsToWatchOut;

        /// <summary>The Ball as well, unless it is a Half of the Split Screen.</summary>
        Ball FollowedBall => autoball && onlyOne == null ? autoball.Ball : null;

        /// <summary>From where the whole Track or Arena just fits on the screen in its current shape.</summary>
        public Pose FullTrackView
        {
            get
            {
                var rotation = Quaternion.Euler(steepAngle, 0f, 0f);
                visibleRoad.Clear();
                if (arena) AddArena();
                else AddRoad(0, track.CentreLine.Count);
                return new Pose(FrameOfRoad(rotation).Position, rotation);
            }
        }

        void Awake() => view = GetComponent<Camera>();

        // No time passes while the Race is paused, but smoothing divides by it.
        void LateUpdate() => Follow(Mathf.Max(Time.deltaTime, LeastDeltaTime));

        /// <summary>Moves on by one frame.</summary>
        public void Follow(float deltaTime)
        {
            followed = Followed;
            secondsWithOthers = Own.All(IsGone) ? secondsWithOthers + deltaTime : 0f;
            if (followed.Count == 0)
            {
                var all = FullTrackView;
                transform.SetPositionAndRotation(all.position, all.rotation);
                return;
            }

            var time = hasStarted ? smoothTime : 0f;
            var timeOfTurning = hasStarted ? smoothTimeOfTurning : 0f;
            hasStarted = true;

            CollectWhatIsAlwaysShown(deltaTime);
            var between = always.Aggregate(Vector3.zero, (sum, thing) => sum + thing.place) / always.Count;
            // Makes up for what smoothing lags behind.
            var lead = always.Aggregate(Vector3.zero, (sum, thing) => sum + thing.velocity) / always.Count * time;
            middle = Vector3.SmoothDamp(middle, between + lead, ref middleVelocity, time, Mathf.Infinity, deltaTime);
            var direction = LookAhead();
            var apart = Mathf.InverseLerp(closeTogether, farApart, always.Max(thing => Vector3.Distance(thing.place, between)));
            down = Mathf.SmoothDamp(down, Mathf.Lerp(flatAngle, steepAngle, apart), ref downVelocity, timeOfTurning, Mathf.Infinity, deltaTime);
            // Nothing towards the camera or away from it, the most where the road leads straight to the side.
            aside = Mathf.SmoothDamp(aside, swing * (1f - apart) * direction.x, ref asideVelocity, timeOfTurning, Mathf.Infinity, deltaTime);

            var rotation = Quaternion.Euler(down, aside, 0f);
            var target = KeepPlayersInView(KeepAway(PlaceToSeeRoad(rotation), rotation), rotation);
            offset = Vector3.SmoothDamp(offset, Quaternion.Inverse(rotation) * (target - between), ref offsetVelocity, time, Mathf.Infinity, deltaTime);
            var place = middle + rotation * offset;
            var kept = KeepPlayersInView(place, rotation);
            // On the way to others it is not there yet.
            transform.SetPositionAndRotation(secondsWithOthers > 0f ? Vector3.Lerp(place, kept, secondsWithOthers / SecondsToGetToOthers) : kept, rotation);
        }

        /// <summary>The Vehicles of the Players and the Ball.</summary>
        void CollectWhatIsAlwaysShown(float deltaTime)
        {
            always.Clear();
            foreach (var vehicle in followed) always.Add((PlaceToFollow(vehicle, deltaTime), vehicle.GetComponent<Rigidbody>().linearVelocity, VehicleRadius));
            if (FollowedBall is { } ball) always.Add((ball.transform.position, ball.Body.linearVelocity, ball.Radius));
        }

        /// <summary>Where it is. After a Swap the camera does not jump there with it, but glides.</summary>
        Vector3 PlaceToFollow(Vehicle vehicle, float deltaTime)
        {
            var place = vehicle.transform.position;
            var swaps = vehicle.GetComponent<PowerUps>().State.Swaps;
            if (!jumps.TryGetValue(vehicle, out var jump)) jumps[vehicle] = jump = new Jump { Swaps = swaps };
            if (swaps != jump.Swaps)
            {
                (jump.Swaps, jump.Back, jump.SecondsLeft) = (swaps, jump.Followed - place, SecondsToGetToOtherPlace);
                // It may be anywhere now.
                places.Remove(vehicle);
            }
            else jump.SecondsLeft = Mathf.Max(0f, jump.SecondsLeft - deltaTime);
            return jump.Followed = place + jump.Back * Mathf.SmoothStep(0f, 1f, jump.SecondsLeft / SecondsToGetToOtherPlace);
        }

        /// <summary>With its Goals, if it has any.</summary>
        void AddArena()
        {
            visibleRoad.AddRange(arena.Outline);
            for (var side = -1; side <= 1; side += 2) AddGoal(side);
        }

        /// <summary>From the line to the back and up to the bar.</summary>
        void AddGoal(int side)
        {
            if (arena.Goals.x == 0f) return;
            for (var corner = 0; corner < 8; corner++)
                visibleRoad.Add(arena.MiddleOfGoal(side) + new Vector3(side * arena.Goals.z * (corner & 1), arena.Goals.y * (corner >> 1 & 1), arena.Goals.x * ((corner >> 2) - 0.5f)));
        }

        /// <summary>Collects the road that each Player has to see.</summary>
        /// <returns>Where it leads to from the Vehicles on average, shorter than 1 if they drive in different directions.</returns>
        Vector3 LookAhead()
        {
            visibleRoad.Clear();
            if (arena)
            {
                LookAround();
                return Vector3.zero;
            }
            var direction = Vector3.zero;
            foreach (var vehicle in followed)
            {
                var place = vehicle.transform.position;
                var (last, looksBack) = LastPlaceOf(vehicle);
                var nearest = track.NearestPoint(place, last);
                var velocity = vehicle.GetComponent<Rigidbody>().linearVelocity;
                var speed = Vector3.Dot(velocity, track.ForwardAt(nearest));
                looksBack = looksBack ? speed < SpeedToLookAhead : speed < -SpeedToLookBack;
                places[vehicle] = (nearest, looksBack);

                var ahead = Mathf.RoundToInt(Mathf.Max(leastAhead, velocity.magnitude * secondsAhead));
                var first = looksBack ? nearest - ahead : nearest - MetresShownBehind;
                AddRoad(first, ahead + MetresShownBehind);
                var goal = track.PointBeside(Wrap(looksBack ? nearest - ahead / 2 : nearest + ahead / 2), 0f);
                direction += Vector3.ProjectOnPlane(goal - place, Vector3.up).normalized;
            }
            foreach (var vehicle in Own)
                if (vehicle.GetComponent<EjectorSeat>().Balloon is { IsOpen: true } balloon && followed.Contains(vehicle.GetComponent<Balloon>().Above) && balloon.HasArrived) visibleRoad.Add(balloon.Top);
            return direction / followed.Count;
        }

        /// <summary>Collects what is around each Player, as far as the Arena reaches, and every Goal that is as close. Others can come from anywhere.</summary>
        void LookAround()
        {
            foreach (var vehicle in followed)
            {
                var place = vehicle.transform.position;
                for (var degrees = 0f; degrees < 360f; degrees += DegreesBetweenViews)
                    visibleRoad.Add(arena.Inside(place + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * metresAround, 0f));
                for (var side = -1; side <= 1; side += 2)
                    if (Mathf.Abs(arena.MiddleOfGoal(side).x - place.x) < metresAround) AddGoal(side);
            }
        }

        (int? nearest, bool looksBack) LastPlaceOf(Vehicle vehicle) => places.TryGetValue(vehicle, out var known) ? known : ((int?)null, false);

        /// <param name="from">The first point of the centre line. May be negative.</param>
        void AddRoad(int from, int count)
        {
            for (var i = from; i < from + count; i++)
                for (var side = -1; side <= 1; side += 2)
                    visibleRoad.Add(track.PointBeside(Wrap(i), side * track.RoadWidth / 2f));
        }

        int Wrap(int point) => (point + track.CentreLine.Count) % track.CentreLine.Count;

        CameraFrame FrameOfRoad(Quaternion rotation)
        {
            var frame = new CameraFrame(view, rotation, shareOfScreen);
            foreach (var place in visibleRoad) frame.Include(place);
            return frame;
        }

        Vector3 PlaceToSeeRoad(Quaternion rotation)
        {
            var frame = FrameOfRoad(rotation);
            foreach (var (place, _, radius) in always) frame.Include(place, radius);
            return frame.Position;
        }

        Vector3 KeepAway(Vector3 position, Quaternion rotation)
        {
            var forward = rotation * Vector3.forward;
            var tooClose = Mathf.Max(0f, always.Max(thing => nearLimit - Vector3.Dot(thing.place - position, forward)));
            return position - forward * tooClose;
        }

        /// <summary>
        /// Only changes something when a Vehicle jumps, as in a Reset, or is much faster than the camera.
        /// </summary>
        Vector3 KeepPlayersInView(Vector3 position, Quaternion rotation)
        {
            var frame = new CameraFrame(view, rotation, shareOfScreen: 1f);
            foreach (var (place, _, radius) in always) frame.Include(place, radius);
            return frame.Adjust(position);
        }

        /// <summary>What the camera knows about the last Swap of a Vehicle.</summary>
        sealed class Jump
        {
            public int Swaps;

            /// <summary>To where it was before.</summary>
            public Vector3 Back;

            public float SecondsLeft;

            /// <summary>The place that was followed in the last frame.</summary>
            public Vector3 Followed;
        }
    }
}
