using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Spreads the oil over the ground below it, whatever shape that has, and lets it fade before it is gone.</summary>
    [RequireComponent(typeof(OilSlick), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class OilSlickLook : MonoBehaviour
    {
        const float HeightAboveGround = 0.06f;
        const float SecondsToSpread = 0.35f;
        const float SecondsToFade = 1.5f;

        static readonly int SpreadId = Shader.PropertyToID("_Spread");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");

        OilSlick slick;
        new Renderer renderer;
        MaterialPropertyBlock properties;
        Mesh mesh;
        float spread;

        void Awake()
        {
            slick = GetComponent<OilSlick>();
            renderer = GetComponent<Renderer>();
            properties = new MaterialPropertyBlock();
        }

        void Start() => GetComponent<MeshFilter>().sharedMesh = mesh = GroundDisc.Lay("Oil Slick", transform, OilSlick.Radius, HeightAboveGround);

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            spread = Mathf.MoveTowards(spread, 1f, Time.deltaTime / SecondsToSpread);
            properties.SetFloat(SpreadId, spread);
            properties.SetFloat(StrengthId, Mathf.Clamp01(slick.SecondsLeft / SecondsToFade));
            renderer.SetPropertyBlock(properties);
        }
    }
}
