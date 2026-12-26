using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a spring shoot out below the Vehicle when it jumps.</summary>
    [RequireComponent(typeof(PowerUps))]
    public sealed class JumpSpringLook : MonoBehaviour
    {
        const float ShareToStretch = 0.2f;
        const float Length = 1.7f;

        [SerializeField, Tooltip("1 m long, downwards from the floor of the Vehicle")] Transform spring;

        PowerUps powerUps;

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            LateUpdate();
        }

        void LateUpdate()
        {
            var left = powerUps.State.SecondsLeftOfSpring / PowerUpRules.SecondsOfSpring;
            spring.gameObject.SetActive(left > 0f);
            var share = Mathf.Min((1f - left) / ShareToStretch, left / (1f - ShareToStretch));
            spring.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, share * Length));
        }
    }
}
