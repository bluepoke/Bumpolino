using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows a cannonball on its way from the Fort to the road. Purely visual.</summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class CannonballLook : MonoBehaviour
    {
        [SerializeField] Contest race;
        [SerializeField] Fort fort;
        [SerializeField, Min(0), Tooltip("Of the Fort")] int shot;

        new Renderer renderer;

        /// <summary>Which of the shots of the Fort it shows.</summary>
        public int Shot => shot;

        void Awake() => renderer = GetComponent<Renderer>();

        void LateUpdate()
        {
            var share = fort.SecondsSinceShot(shot, race.SecondsSinceGreen) / fort.SecondsOfFlight;
            renderer.enabled = share is > 0f and < 1f;
            if (renderer.enabled) transform.position = fort.PlaceOfCannonball(shot, share);
        }
    }
}
