using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the legs of an animal, such as a wild boar, swing back and forth as it trots along. Purely visual.</summary>
    public sealed class TrotLook : MonoBehaviour
    {
        // m. Whatever moves farther in a frame was put there.
        const float FarthestStep = 3f;

        // Radians for every m.
        const float Pace = 3.4f;

        [SerializeField, Tooltip("Turn around where they are attached. Every other one swings forwards")] Transform[] legs;
        [SerializeField, Tooltip("Bobs up and down")] Transform body;
        [SerializeField, Min(0f)] float degrees = 32f;
        [SerializeField, Min(0f), Tooltip("m")] float bobbing = 0.08f;

        Vector3 last;
        float metres;
        float height;

        void Awake() => height = body.localPosition.y;

        void OnEnable() => last = transform.position;

        void LateUpdate()
        {
            var way = Vector3.Distance(transform.position, last);
            last = transform.position;
            if (way < FarthestStep) metres += way;
            for (var i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(degrees * Mathf.Sin(metres * Pace + i % 2 * Mathf.PI), 0f, 0f);
            var place = body.localPosition;
            body.localPosition = new Vector3(place.x, height + bobbing * Mathf.Abs(Mathf.Sin(metres * Pace)), place.z);
        }
    }
}
