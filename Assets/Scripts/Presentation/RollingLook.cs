using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets something round, such as a tumbleweed, roll the way it moves and hop a little. Purely visual.</summary>
    public sealed class RollingLook : MonoBehaviour
    {
        // m. Whatever moves farther in a frame was put there.
        const float FarthestRoll = 3f;

        [SerializeField, Tooltip("What rolls. Its middle is in the middle of the ball")] Transform ball;
        [SerializeField, Min(0.1f), Tooltip("m")] float radius = 1f;
        [SerializeField, Min(0f), Tooltip("m")] float heightOfHops;
        [SerializeField, Min(0.1f), Tooltip("m")] float lengthOfHops = 5f;

        Vector3 last;
        float metres;

        void OnEnable() => last = transform.position;

        void LateUpdate()
        {
            var way = transform.position - last;
            last = transform.position;
            if (way.magnitude > FarthestRoll) return;
            metres += way.magnitude;
            ball.rotation = Quaternion.AngleAxis(way.magnitude / radius * Mathf.Rad2Deg, Vector3.Cross(transform.up, way)) * ball.rotation;
            ball.localPosition = Vector3.up * (radius + heightOfHops * Mathf.Abs(Mathf.Sin(Mathf.PI * metres / lengthOfHops)));
        }
    }
}
