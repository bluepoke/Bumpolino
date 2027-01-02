using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Follows the only Player on this PC from behind and a little above and looks ahead to the horizon, if that is what was
    /// chosen in the menu. Takes the picture over from the Shared Zoom, and hands it back once they are out of a Knockout.
    /// </summary>
    // After the Shared Zoom, and before the view of the finish and whatever turns to the camera.
    [RequireComponent(typeof(SharedZoom)), DefaultExecutionOrder(-30)]
    public sealed class ChaseView : MonoBehaviour
    {
        // m from the middle of the Vehicle to the camera, and to the place that it looks at.
        const float Behind = 9f;
        const float Above = 4f;
        const float Ahead = 8f;
        const float AboveAhead = 0.3f;

        // m above the middle of the Vehicle, where the Driver sits. Always in the picture.
        const float AboveMiddle = 1.2f;

        // m between the camera and whatever is around it.
        const float Room = 0.45f;

        // m that are left to a Roof or a Bridge. If the camera touched it, it would be in its way everywhere.
        const float Gap = 0.05f;

        // m
        const float LeastAboveGround = 1.2f;

        // m above the road that are looked at for a Roof or a Bridge, and how often.
        const float HighestRoof = 9f;
        const int MetresBetweenLooksUp = 2;

        // m. Some of it because the middle of a Vehicle is above the road.
        const float RoomBelowRoof = 1.5f;

        // Degrees from the lower to the upper edge of the picture.
        const float FieldOfView = 55f;

        // m. The usual one is for a camera high above.
        const float NearPlane = 0.3f;

        const float SecondsToTurn = 0.26f;

        // Degrees per second.
        const float FastestTurn = 170f;

        // Degrees per second. No Vehicle is steered around that fast.
        const float Spinning = 200f;

        // For how long it stays calm after that.
        const float SecondsToCalmDown = 0.35f;

        // For bumps in the road and for landings.
        const float SecondsToRise = 0.16f;
        const float SecondsToTilt = 0.35f;
        const float SecondsToGrow = 0.3f;

        // Once nothing is in the way any more. It comes closer at once.
        const float SecondsToGoBack = 0.5f;

        // m of the road that say how steep it is.
        const int MetresBehind = 6;
        const int MetresAhead = 16;

        // Degrees. On a steeper road it would be behind the foot of the hill, and too low to see over the Vehicle.
        const float SteepestUphill = 5f;

        // Whoever gets further in one frame, in m, was put there.
        const float FarthestStep = 3f;

        // m along the road between the places whose surroundings it knows, which reach further.
        const int MetresToLookAgain = 20;

        // Degrees. Whoever is turned further in one frame, was turned round by a Reset.
        const float FarthestTurn = 45f;

        // To the Shared Zoom. No slower than the ejector seat flies up.
        const float SecondsToHandOver = 0.6f;

        static readonly int DistanceId = Shader.PropertyToID("_Distance");

        static ChaseView current;

        [SerializeField] Race race;
        [SerializeField] LocalPlayers players;
        [SerializeField, Tooltip("Instead of the single colour behind everything")] Material sky;

        SharedZoom zoom;
        FinishView finish;
        Camera view;
        Skybox skybox;
        Surroundings surroundings;
        bool isWanted;
        float usualNearPlane;

        Vehicle followed;
        SwapGlide glide;
        Pose pose;

        // 1 as long as it follows somebody, 0 once the Shared Zoom has the picture.
        float share;

        Vector3 lastPlace;
        float lastFacing;
        float secondsToCalmDown;
        int? nearest;
        float heading, headingVelocity;

        // Degrees to where it looked before a Swap.
        float turnBack;
        float goal;
        float height, heightVelocity;
        float tilt, tiltVelocity;
        float size, sizeVelocity;
        float above, aboveVelocity;
        float behind, behindVelocity;

        /// <summary>Whether it has the picture on this PC, at least in part. Not in the Highlights.</summary>
        public static bool IsShown => current && current.share > 0f && !Highlights.HaveThePicture;

        /// <summary>The Vehicle that it follows, also in the view of the finish. Null if it doesn't have the picture, or not any more.</summary>
        public static Vehicle Followed => IsShown && current.followed ? current.followed : null;

        /// <summary>The Vehicle that is seen from right behind. Null in the view of the finish as well.</summary>
        public static Vehicle SeenFromBehind => Followed is { } vehicle && !(current.finish && current.finish.IsShowing) ? vehicle : null;

        void Awake()
        {
            zoom = GetComponent<SharedZoom>();
            finish = GetComponent<FinishView>();
            view = GetComponent<Camera>();
            usualNearPlane = view.nearClipPlane;
            // That of this PC, not that of the Leader in a network game.
            isWanted = GameOptions.Load().HasChaseView;
        }

        void OnEnable() => current = this;

        void OnDisable()
        {
            LetGo();
            if (current == this) current = null;
        }

        void OnDestroy() => surroundings?.Close();

        void LateUpdate() => Follow(Time.deltaTime);

        /// <summary>The Vehicle of the only Player here. In a network game several of them arrive one after the other.</summary>
        Vehicle ToFollow =>
            isWanted && players.Vehicles.Count == 1 && RaceSetup.Current is not { IsShared: true, Players: { Count: > 1 } } && !players.Vehicles[0].IsOut ? players.Vehicles[0] : null;

        /// <summary>Moves on by one frame, after the Shared Zoom.</summary>
        public void Follow(float deltaTime)
        {
            var vehicle = ToFollow;
            if (!vehicle && share == 0f) return;
            if (vehicle != followed && vehicle)
            {
                (followed, glide) = (vehicle, new SwapGlide(vehicle));
                Begin(vehicle.transform.position);
            }
            // While it is paused, everything stays as it is.
            if (vehicle && (deltaTime > 0f || share == 0f)) pose = PoseBehind(vehicle, deltaTime);
            if (!vehicle) followed = null;
            share = vehicle ? 1f : Mathf.MoveTowards(share, 0f, deltaTime / SecondsToHandOver);
            if (share == 0f)
            {
                LetGo();
                return;
            }
            var amount = Mathf.SmoothStep(0f, 1f, share);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, pose.position, amount), Quaternion.Slerp(transform.rotation, pose.rotation, amount));
            view.fieldOfView = Mathf.Lerp(zoom.FieldOfView, FieldOfView, amount);
            view.nearClipPlane = NearPlane;
            ShowSky(!Highlights.HaveThePicture);
        }

        /// <summary>Everything is as the Shared Zoom needs it.</summary>
        void LetGo()
        {
            (share, followed) = (0f, null);
            if (!view) return;
            (view.fieldOfView, view.nearClipPlane) = (zoom.FieldOfView, usualNearPlane);
            ShowSky(false);
        }

        void ShowSky(bool isShown)
        {
            if (isShown && !skybox) (skybox = gameObject.AddComponent<Skybox>()).material = sky;
            view.clearFlags = isShown ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            // In the colours of the Weather.
            if (isShown) Shader.SetGlobalColor(DistanceId, view.backgroundColor);
        }

        /// <summary>Right behind the Vehicle, as after a Reset.</summary>
        void Begin(Vector3 place)
        {
            surroundings ??= LookAround();
            heading = goal = lastFacing = FacingOf(followed) ?? followed.transform.eulerAngles.y;
            (lastPlace, height, size, nearest) = (place, place.y, followed.Size, null);
            tilt = TiltOfRoad(place);
            above = HeightBelowRoof(Above * size);
            behind = Behind * size;
            headingVelocity = heightVelocity = tiltVelocity = sizeVelocity = aboveVelocity = behindVelocity = secondsToCalmDown = 0f;
        }

        Pose PoseBehind(Vehicle vehicle, float deltaTime)
        {
            var hasSwapped = glide.Step(deltaTime, out var place);
            if (hasSwapped) nearest = null;
            else if (!glide.IsUnderway && (Vector3.Distance(place, lastPlace) > FarthestStep || IsTurnedRound(vehicle))) Begin(place);
            lastPlace = place;

            if (glide.IsUnderway) TurnAfterSwap(vehicle, hasSwapped);
            else TurnTo(vehicle, deltaTime);
            height = Mathf.SmoothDamp(height, place.y, ref heightVelocity, SecondsToRise, Mathf.Infinity, deltaTime);
            tilt = Mathf.SmoothDamp(tilt, TiltOfRoad(place), ref tiltVelocity, SecondsToTilt, Mathf.Infinity, deltaTime);
            size = Mathf.SmoothDamp(size, vehicle.Size, ref sizeVelocity, SecondsToGrow, Mathf.Infinity, deltaTime);
            above = Mathf.SmoothDamp(above, HeightBelowRoof(Above * size), ref aboveVelocity, SecondsToGrow, Mathf.Infinity, deltaTime);
            var eased = new Vector3(place.x, height, place.z);
            return LookFrom(eased, place + Vector3.up * (AboveMiddle * size), deltaTime);
        }

        /// <summary>Turns to where the other one drove, so that it is behind the Vehicle when it gets there.</summary>
        void TurnAfterSwap(Vehicle vehicle, bool hasSwapped)
        {
            goal = lastFacing = FacingOf(vehicle) ?? lastFacing;
            if (hasSwapped) turnBack = Mathf.DeltaAngle(goal, heading);
            heading = goal + turnBack * glide.ShareLeft;
            headingVelocity = secondsToCalmDown = 0f;
        }

        /// <summary>Turns with the Vehicle, a little later. Not while that spins or its Driver is gone.</summary>
        void TurnTo(Vehicle vehicle, float deltaTime)
        {
            var facing = FacingOf(vehicle) ?? lastFacing;
            var isSpinning = Mathf.Abs(Mathf.DeltaAngle(lastFacing, facing)) > Spinning * deltaTime;
            secondsToCalmDown = isSpinning || vehicle.IsDriverless ? SecondsToCalmDown : secondsToCalmDown - deltaTime;
            lastFacing = facing;
            if (secondsToCalmDown <= 0f) goal = facing;
            heading = Mathf.SmoothDampAngle(heading, goal, ref headingVelocity, SecondsToTurn, FastestTurn, deltaTime);
        }

        bool IsTurnedRound(Vehicle vehicle) => FacingOf(vehicle) is { } facing && Mathf.Abs(Mathf.DeltaAngle(lastFacing, facing)) > FarthestTurn;

        /// <returns>Degrees. Null for one that stands on its nose.</returns>
        static float? FacingOf(Vehicle vehicle)
        {
            var forward = vehicle.transform.forward;
            return Mathf.Abs(forward.y) < 0.9f ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : (float?)null;
        }

        /// <summary>How steeply the road rises there, in degrees in the direction of the camera. Jumps and the Vehicle itself don't matter.</summary>
        float TiltOfRoad(Vector3 place)
        {
            var track = race.Track;
            nearest = track.NearestPoint(place, nearest);
            var count = track.CentreLine.Count;
            var way = track.CentreLine[(nearest.Value + MetresAhead) % count] - track.CentreLine[(nearest.Value - MetresBehind + count) % count];
            var flat = Vector3.ProjectOnPlane(way, Vector3.up);
            return Mathf.Min(SteepestUphill, Mathf.Atan2(way.y, flat.magnitude) * Mathf.Rad2Deg * Vector3.Dot(flat.normalized, Quaternion.Euler(0f, heading, 0f) * Vector3.forward));
        }

        /// <summary>Not into the Roof or the Bridge above the road, neither where the camera is nor where it gets to.</summary>
        float HeightBelowRoof(float wanted)
        {
            var track = race.Track;
            var count = track.CentreLine.Count;
            for (var metres = -Mathf.RoundToInt(Behind * size) - MetresBehind; metres <= MetresBehind; metres += MetresBetweenLooksUp)
            {
                var point = (nearest.Value + metres + count) % count;
                var room = Mathf.Min(track.RoomBeneathRoof(point) ?? HighestRoof, surroundings.FreeWay(track.CentreLine[point] + Vector3.up, Vector3.up * HighestRoof, 0f) + 1f);
                if (room < HighestRoof) wanted = Mathf.Min(wanted, room - RoomBelowRoof);
            }
            return wanted;
        }

        /// <summary>Looks from behind over the Vehicle, as far away from it as what is around leaves room.</summary>
        /// <param name="middle">Of the Vehicle, without every bump in the road.</param>
        /// <param name="driver">Has to be seen.</param>
        Pose LookFrom(Vector3 middle, Vector3 driver, float deltaTime)
        {
            var turn = Quaternion.Euler(-tilt, heading, 0f);
            // First up, then back, so that it sees over whatever is low.
            var up = Vector3.up * Mathf.Max(0f, middle.y + above - driver.y);
            var top = driver + up.normalized * Mathf.Max(0f, surroundings.FreeWay(driver, up, Room) - Gap);
            var back = middle + turn * new Vector3(0f, above, -Behind * size) - top;
            var shareOfWay = surroundings.FreeWay(top, back, Room) / back.magnitude;
            while (shareOfWay > 0.1f && IsHidden(driver, top + back * shareOfWay)) shareOfWay -= 0.1f;
            var free = shareOfWay * Behind * size;
            behind = free < behind ? free : Mathf.SmoothDamp(behind, free, ref behindVelocity, SecondsToGoBack, Mathf.Infinity, deltaTime);
            if (free <= behind) behindVelocity = 0f;

            var place = top + back * (behind / (Behind * size));
            if (surroundings.GroundAt(place) is { } ground) place.y = Mathf.Max(place.y, ground + LeastAboveGround);
            // Looks down at the Vehicle if there is no room behind it.
            var ahead = middle + turn * new Vector3(0f, AboveAhead, Ahead) * (behind / Behind);
            return new Pose(place, Quaternion.LookRotation(ahead - place));
        }

        bool IsHidden(Vector3 driver, Vector3 camera) => surroundings.FreeWay(driver, camera - driver, Room / 2f) < Vector3.Distance(driver, camera) - 0.01f;

        /// <summary>All along the road before the start, because it takes too long while somebody drives.</summary>
        Surroundings LookAround()
        {
            var found = new Surroundings(race.Track, FindObjectsByType<MeshRenderer>().Where(IsMoving));
            for (var metres = 0; metres < race.Track.CentreLine.Count; metres += MetresToLookAgain) found.LookAt(race.Track.CentreLine[metres]);
            return found;
        }

        static bool IsMoving(MeshRenderer shown) => shown.GetComponentInParent<Rigidbody>() || shown.GetComponentInParent<Obstacle>() || shown.GetComponentInParent<PowerUpCrate>();
    }
}
