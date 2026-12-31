using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows in time where a cannonball will land on the road: a ring from the moment the cannon fires, and in it the shadow
    /// of the ball, which fills the ring when it lands.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class LandingMark : MonoBehaviour, IRepaints
    {
        const float SecondsToFade = 0.4f;

        static readonly int NearId = Shader.PropertyToID("_Near");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");

        [SerializeField] Contest race;
        [SerializeField] Fort fort;
        [SerializeField, Min(0), Tooltip("Of the Fort")] int shot;
        [SerializeField, Min(0.1f), Tooltip("m. As far as the ball hits somebody")] float radius = 2.2f;

        new Renderer renderer;
        MaterialPropertyBlock properties;
        Mesh mesh;

        /// <summary>Which of the shots of the Fort it belongs to.</summary>
        public int Shot => shot;

        /// <summary>From 0 when the cannon fires to 1 when the ball lands. Null while nothing is to be seen.</summary>
        public float? Near { get; private set; }

        IEnumerable<Renderer> IRepaints.Repainted => new[] { renderer };

        void Awake()
        {
            renderer = GetComponent<Renderer>();
            properties = new MaterialPropertyBlock();
            renderer.enabled = false;
        }

        void Start()
        {
            transform.position = fort.TargetOf(shot).position;
            GetComponent<MeshFilter>().sharedMesh = mesh = GroundPatch.Lay(transform, radius, "Landing Mark");
        }

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            var passed = fort.SecondsSinceShot(shot, race.SecondsSinceGreen);
            var isShown = passed > 0f && passed < fort.SecondsOfFlight + SecondsToFade;
            Near = isShown ? Mathf.Clamp01(passed / fort.SecondsOfFlight) : null;
            renderer.enabled = isShown;
            if (!isShown) return;
            properties.SetFloat(NearId, Near.Value);
            properties.SetFloat(StrengthId, Mathf.Min(Mathf.Clamp01(passed / SecondsToFade), 1f - Mathf.Clamp01((passed - fort.SecondsOfFlight) / SecondsToFade)));
            renderer.SetPropertyBlock(properties);
        }
    }
}
