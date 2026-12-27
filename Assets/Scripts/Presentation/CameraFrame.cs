using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Finds positions from which a camera sees a number of places without being turned any further.</summary>
    struct CameraFrame
    {
        // Width by height.
        const float UsualScreen = 16f / 9f;

        readonly Quaternion rotation;
        readonly Quaternion toView;
        readonly Vector2 slope;

        // Each edge of the picture is a plane that has to touch the outermost place. All in the directions of the
        // camera: x to the right, y upwards, z into the picture.
        float left, right, bottom, top;

        /// <param name="rotation">That the camera has or is about to get.</param>
        /// <param name="shareOfScreen">That the places may fill.</param>
        public CameraFrame(Camera view, Quaternion rotation, float shareOfScreen)
        {
            this.rotation = rotation;
            toView = Quaternion.Inverse(rotation);
            slope = SlopeOf(view, shareOfScreen);
            left = right = bottom = top = float.MinValue;
        }

        /// <summary>From where the places just fit into the middle of the picture.</summary>
        public Vector3 Position => rotation * new Vector3((right - left) / 2f, (top - bottom) / 2f, FarthestIn);

        /// <summary>How far into the picture the camera can move without losing a place.</summary>
        float FarthestIn => Mathf.Min(-(left + right) / (2f * slope.x), -(bottom + top) / (2f * slope.y));

        /// <param name="radius">Of something around the place that has to be visible as well.</param>
        public void Include(Vector3 place, float radius = 0f)
        {
            var point = toView * place;
            var roomX = radius * Mathf.Sqrt(1f + slope.x * slope.x);
            var roomY = radius * Mathf.Sqrt(1f + slope.y * slope.y);
            left = Mathf.Max(left, -point.x - slope.x * point.z + roomX);
            right = Mathf.Max(right, point.x - slope.x * point.z + roomX);
            bottom = Mathf.Max(bottom, -point.y - slope.y * point.z + roomY);
            top = Mathf.Max(top, point.y - slope.y * point.z + roomY);
        }

        /// <summary>The camera position closest to the given one that sees all places. Goes back only if moving sideways is not enough.</summary>
        public Vector3 Adjust(Vector3 position)
        {
            var camera = toView * position;
            var distance = Mathf.Min(camera.z, FarthestIn);
            return rotation * new Vector3(
                Mathf.Clamp(camera.x, right + slope.x * distance, -left - slope.x * distance),
                Mathf.Clamp(camera.y, top + slope.y * distance, -bottom - slope.y * distance),
                distance);
        }

        /// <summary>How many times as far away a camera has to be as on a usual screen, if its picture is narrower, to show as much from left to right.</summary>
        public static float TimesFurther(Camera view) => Mathf.Max(1f, UsualScreen / view.aspect);

        /// <summary>How steeply the edges of the picture lead away from its middle.</summary>
        static Vector2 SlopeOf(Camera view, float shareOfScreen)
        {
            var upwards = Mathf.Tan(view.fieldOfView / 2f * Mathf.Deg2Rad) * shareOfScreen;
            return new Vector2(upwards * view.aspect, upwards);
        }
    }
}
