using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Moves the camera as close as possible while the whole Track stays on the screen. Keeps its angle.</summary>
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class FullTrackView : MonoBehaviour
    {
        [SerializeField] Track track;
        [SerializeField, Range(0.5f, 1f), Tooltip("Share of the screen that the Track may fill")] float share = 0.94f;

        float framedAspect;

        void LateUpdate()
        {
            if (!track || Application.isPlaying && GetComponent<Camera>().aspect == framedAspect) return;
            Frame();
        }

        /// <summary>Uses the angle, field of view and screen shape that the camera has now.</summary>
        public void Frame()
        {
            var view = GetComponent<Camera>();
            framedAspect = view.aspect;
            var slopeY = Mathf.Tan(view.fieldOfView / 2f * Mathf.Deg2Rad) * share;
            var slopeX = slopeY * view.aspect;

            // Each edge of the picture is a plane that has to touch the outermost point of the Track. All in the
            // directions of the camera: x to the right, y upwards, z into the picture.
            float left = float.MinValue, right = left, bottom = left, top = left;
            var toView = Quaternion.Inverse(transform.rotation);
            for (var i = 0; i < track.CentreLine.Count; i++)
                for (var side = -1; side <= 1; side += 2)
                {
                    var point = toView * (track.CentreLine[i] + track.RightAt(i) * (side * track.RoadWidth / 2f));
                    left = Mathf.Max(left, -point.x - slopeX * point.z);
                    right = Mathf.Max(right, point.x - slopeX * point.z);
                    bottom = Mathf.Max(bottom, -point.y - slopeY * point.z);
                    top = Mathf.Max(top, point.y - slopeY * point.z);
                }

            var distance = Mathf.Min(-(left + right) / (2f * slopeX), -(bottom + top) / (2f * slopeY));
            transform.position = transform.rotation * new Vector3((right - left) / 2f, (top - bottom) / 2f, distance);
        }
    }
}
