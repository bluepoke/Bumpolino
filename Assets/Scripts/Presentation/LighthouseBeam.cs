using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the light of a lighthouse sweep all around.</summary>
    public sealed class LighthouseBeam : MonoBehaviour
    {
        [SerializeField, Min(2f)] float secondsPerTurn = 9f;

        void Update() => transform.localRotation = Quaternion.Euler(0f, Time.time / secondsPerTurn * 360f, 0f);
    }
}
