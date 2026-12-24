using System.Collections.Generic;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Follows all Players on this PC and shows the part of the Track that lies ahead of each. Keeps the angle of
    /// the camera. Moves no further away than the Full Track View, unless a Player would leave the screen.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SharedZoom : MonoBehaviour
    {
        const int MetresShownBehind = 8;

        // A little less than all of it, because a Vehicle is larger than its position.
        const float ShareOfScreenToStayIn = 0.95f;

        [SerializeField] Track track;
        [SerializeField] LocalPlayers players;
        [SerializeField, Range(0.05f, 1f), Tooltip("Share of the Track ahead of each Vehicle that stays visible")] float shareAhead = 0.25f;
        [SerializeField, Range(0.5f, 1f), Tooltip("Share of the screen that the visible part may fill")] float shareOfScreen = 0.88f;
        [SerializeField, Min(10f), Tooltip("m between camera and Vehicles at the least")] float nearLimit = 65f;
        [SerializeField, Min(0f), Tooltip("Seconds the camera takes to catch up")] float smoothTime = 0.5f;

        readonly Dictionary<Vehicle, int> nearestPoints = new Dictionary<Vehicle, int>();
        Camera view;
        Vector3 velocity;
        bool hasStarted;

        /// <summary>From where the whole Track just fits on the screen in its current shape.</summary>
        public Vector3 FullTrackView
        {
            get
            {
                var frame = new CameraFrame(view, shareOfScreen);
                IncludeRoad(ref frame, 0, track.CentreLine.Count);
                return frame.Position;
            }
        }

        void Awake() => view = GetComponent<Camera>();

        void LateUpdate() => Follow(Time.deltaTime);

        /// <summary>Moves on by one frame.</summary>
        public void Follow(float deltaTime)
        {
            var target = KeepPlayersInView(Target());
            var next = hasStarted ? Vector3.SmoothDamp(transform.position, target, ref velocity, smoothTime, Mathf.Infinity, deltaTime) : target;
            hasStarted = true;
            transform.position = KeepPlayersInView(next);
        }

        Vector3 Target()
        {
            var farthest = FullTrackView;
            if (players.Vehicles.Count == 0) return farthest;

            var frame = new CameraFrame(view, shareOfScreen);
            foreach (var vehicle in players.Vehicles)
            {
                var place = vehicle.transform.position;
                var nearest = track.NearestPoint(place, nearestPoints.TryGetValue(vehicle, out var last) ? last : (int?)null);
                nearestPoints[vehicle] = nearest;
                IncludeRoad(ref frame, nearest - MetresShownBehind, MetresShownBehind + Mathf.RoundToInt(shareAhead * track.CentreLine.Count));
                frame.Include(place);
            }

            var target = frame.Position;
            var tooClose = 0f;
            foreach (var vehicle in players.Vehicles)
                tooClose = Mathf.Max(tooClose, nearLimit - Vector3.Dot(vehicle.transform.position - target, transform.forward));
            target -= transform.forward * tooClose;
            return target.y > farthest.y ? farthest : target;
        }

        /// <summary>
        /// Only changes something when a Vehicle jumps, as in a Reset, or is in a corner of the grass that even the
        /// Full Track View does not show.
        /// </summary>
        Vector3 KeepPlayersInView(Vector3 position)
        {
            if (players.Vehicles.Count == 0) return position;

            var frame = new CameraFrame(view, ShareOfScreenToStayIn);
            foreach (var vehicle in players.Vehicles) frame.Include(vehicle.transform.position);
            return frame.Adjust(position);
        }

        /// <param name="from">The first point of the centre line. May be negative.</param>
        void IncludeRoad(ref CameraFrame frame, int from, int count)
        {
            for (var i = from; i < from + count; i++)
                for (var side = -1; side <= 1; side += 2)
                    frame.Include(track.PointBeside((i + track.CentreLine.Count) % track.CentreLine.Count, side * track.RoadWidth / 2f));
        }
    }
}
