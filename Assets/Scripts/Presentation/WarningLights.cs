using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the lamps on the roof of a slow Obstacle flash in turn, so that it is noticed from afar.</summary>
    public sealed class WarningLights : MonoBehaviour
    {
        [SerializeField] Renderer[] lamps = new Renderer[0];
        [SerializeField] Material lit;
        [SerializeField] Material unlit;
        [SerializeField, Range(0.1f, 1f), Tooltip("Of each lamp. Below about 0.17 s several lamps flash so fast that it can harm people")] float secondsLit = 0.4f;

        void Update()
        {
            var now = (int)(Time.time / secondsLit) % lamps.Length;
            for (var i = 0; i < lamps.Length; i++) lamps[i].sharedMaterial = i == now ? lit : unlit;
        }
    }
}
