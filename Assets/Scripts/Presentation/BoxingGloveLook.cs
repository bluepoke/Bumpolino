using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a boxing glove on a spring shoot out of the front of the Vehicle to whoever it hits, and pulls it back in.</summary>
    [RequireComponent(typeof(PowerUps))]
    public sealed class BoxingGloveLook : MonoBehaviour
    {
        const float ShareToHit = 0.2f;
        const float ShareToReturn = 0.55f;
        const float SizeAtFirst = 0.4f;

        // m that the glove stops short of the middle of the other Vehicle.
        const float InFront = 1.6f;

        [SerializeField, Tooltip("Faces forwards from where it comes out")] Transform glove;
        [SerializeField, Tooltip("1 m long, from where the glove comes out")] Transform spring;

        PowerUps powerUps;
        Vector3 origin;

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            origin = spring.localPosition;
            LateUpdate();
        }

        void LateUpdate()
        {
            var state = powerUps.State;
            var isOut = state.SecondsLeftOfPunch > 0f;
            glove.gameObject.SetActive(isOut);
            spring.gameObject.SetActive(isOut);
            if (!isOut) return;

            var passed = 1f - state.SecondsLeftOfPunch / PowerUpRules.SecondsOfPunch;
            var share = Mathf.Min(1f, passed / ShareToHit, (1f - passed) / (1f - ShareToReturn));
            // The Vehicle may have become larger or smaller meanwhile.
            var way = new Vector3(state.PunchAside, 0f, state.PunchAhead) / transform.localScale.x - origin;
            way.y = 0f;
            var length = Mathf.Max(0.1f, (way.magnitude - InFront) * share);
            var rotation = Quaternion.LookRotation(way);
            glove.SetLocalPositionAndRotation(origin + rotation * Vector3.forward * length, rotation);
            glove.localScale = Vector3.one * Mathf.Lerp(SizeAtFirst, 1f, share);
            spring.localRotation = rotation;
            spring.localScale = new Vector3(1f, 1f, length);
        }
    }
}
