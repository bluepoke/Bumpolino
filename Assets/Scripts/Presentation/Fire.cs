using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the flames of a fire and its light flicker, gently enough for everybody.</summary>
    public sealed class Fire : MonoBehaviour
    {
        const float FlickersPerSecond = 2.2f;
        const float ShareOfFlicker = 0.3f;

        [SerializeField] Transform[] flames;
        [SerializeField] Light glow;

        Vector3[] sizes;
        float brightness;

        void Awake()
        {
            sizes = System.Array.ConvertAll(flames, flame => flame.localScale);
            brightness = glow.intensity;
        }

        void Update()
        {
            // Several fires do not flicker in step.
            var time = Time.time * FlickersPerSecond + transform.position.x;
            for (var i = 0; i < flames.Length; i++) flames[i].localScale = Vector3.Scale(sizes[i], new Vector3(1f, 1f, Flicker(time * 1.5f, i + 1)));
            glow.intensity = brightness * Flicker(time, 0);
        }

        static float Flicker(float time, int which) => 1f - ShareOfFlicker * Mathf.PerlinNoise(time, which * 10f);
    }
}
