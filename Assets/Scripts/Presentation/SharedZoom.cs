using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Follows the Vehicle and shows the part of the Track that lies ahead of it. Keeps the angle of the camera
    /// and moves no further away than the Full Track View.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SharedZoom : MonoBehaviour
    {
        const int MetresShownBehind = 8;

        [SerializeField] Track track;
        [SerializeField] Vehicle vehicle;
        [SerializeField, Range(0.05f, 1f), Tooltip("Share of the Track ahead of the Vehicle that stays visible")] float shareAhead = 0.25f;
        [SerializeField, Range(0.5f, 1f), Tooltip("Share of the screen that the visible part may fill")] float shareOfScreen = 0.88f;
        [SerializeField, Min(10f), Tooltip("m between camera and Vehicle at the least")] float nearLimit = 65f;
        [SerializeField, Min(0f), Tooltip("Seconds the camera takes to catch up")] float smoothTime = 0.5f;

        Camera view;
        Vector3 velocity;
        int? nearestPoint;

        /// <summary>From where the whole Track just fits on the screen in its current shape.</summary>
        public Vector3 FullTrackView => PositionShowing(0, track.CentreLine.Count, null);

        void Awake() => view = GetComponent<Camera>();

        void LateUpdate() => Follow(Time.deltaTime);

        /// <summary>Moves on by one frame.</summary>
        public void Follow(float deltaTime)
        {
            var place = vehicle.transform.position;
            var isFirst = nearestPoint == null;
            nearestPoint = track.NearestPoint(place, nearestPoint);

            var shown = MetresShownBehind + Mathf.RoundToInt(shareAhead * track.CentreLine.Count);
            var target = PositionShowing(nearestPoint.Value - MetresShownBehind, shown, place);
            var tooClose = nearLimit - Vector3.Dot(place - target, transform.forward);
            if (tooClose > 0f) target -= transform.forward * tooClose;
            var farthest = FullTrackView;
            if (target.y > farthest.y) target = farthest;

            transform.position = isFirst ? target : Vector3.SmoothDamp(transform.position, target, ref velocity, smoothTime, Mathf.Infinity, deltaTime);
        }

        /// <param name="from">The first point of the centre line that has to be visible. May be negative.</param>
        /// <param name="extra">Another place that has to be visible, even away from the road.</param>
        Vector3 PositionShowing(int from, int count, Vector3? extra)
        {
            var slopeY = Mathf.Tan(view.fieldOfView / 2f * Mathf.Deg2Rad) * shareOfScreen;
            var slopeX = slopeY * view.aspect;

            // Each edge of the picture is a plane that has to touch the outermost point of the road. All in the
            // directions of the camera: x to the right, y upwards, z into the picture.
            float left = float.MinValue, right = left, bottom = left, top = left;
            var toView = Quaternion.Inverse(transform.rotation);
            for (var i = from; i < from + count; i++)
                for (var side = -1; side <= 1; side += 2)
                    Include(track.PointBeside((i + track.CentreLine.Count) % track.CentreLine.Count, side * track.RoadWidth / 2f));

            if (extra is { } place) Include(place);

            var distance = Mathf.Min(-(left + right) / (2f * slopeX), -(bottom + top) / (2f * slopeY));
            return transform.rotation * new Vector3((right - left) / 2f, (top - bottom) / 2f, distance);

            void Include(Vector3 shown)
            {
                var point = toView * shown;
                left = Mathf.Max(left, -point.x - slopeX * point.z);
                right = Mathf.Max(right, point.x - slopeX * point.z);
                bottom = Mathf.Max(bottom, -point.y - slopeY * point.z);
                top = Mathf.Max(top, point.y - slopeY * point.z);
            }
        }
    }
}
