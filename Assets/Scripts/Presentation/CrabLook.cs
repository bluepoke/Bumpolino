using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the legs of a crab scuttle as it moves. Purely visual.</summary>
    public sealed class CrabLook : MonoBehaviour
    {
        // m. Whatever moves farther in a frame was put there.
        const float FarthestStep = 3f;

        // Radians for every m.
        const float Pace = 7f;
        const float BetweenLegs = 2.1f;

        [SerializeField, Tooltip("Swing in turn around where they are attached")] Transform[] legs;
        [SerializeField, Min(0f)] float degrees = 16f;

        Vector3 last;
        float metres;

        void OnEnable() => last = transform.position;

        void LateUpdate()
        {
            var way = Vector3.Distance(transform.position, last);
            last = transform.position;
            if (way < FarthestStep) metres += way;
            for (var i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(0f, degrees * Mathf.Cos(metres * Pace + i * BetweenLegs), degrees * Mathf.Sin(metres * Pace + i * BetweenLegs));
        }
    }
}
