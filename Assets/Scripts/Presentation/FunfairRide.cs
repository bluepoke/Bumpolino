using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Turns a ride of the funfair, such as the big wheel. It is only for the eye.</summary>
    public sealed class FunfairRide : MonoBehaviour
    {
        [SerializeField] Transform turning;
        [SerializeField] Vector3 axis = Vector3.up;
        [SerializeField, Min(2f)] float secondsPerTurn = 20f;
        [SerializeField, Tooltip("Whatever hangs from it, such as gondolas, and stays upright")] Transform[] hanging = { };

        Quaternion start;

        void Awake() => start = turning.localRotation;

        void Update()
        {
            turning.localRotation = start * Quaternion.AngleAxis(Time.time / secondsPerTurn * 360f, axis);
            foreach (var one in hanging) one.rotation = transform.rotation;
        }
    }
}
