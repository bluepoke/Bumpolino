using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the turbo as flames behind the Vehicle, unless it is electric, and the shield as a bubble around it.</summary>
    [RequireComponent(typeof(PowerUps), typeof(Vehicle))]
    public sealed class PowerUpEffects : MonoBehaviour
    {
        const float FlickersPerSecond = 14f;
        const float ShareOfFlicker = 0.3f;
        const float SecondsToAppear = 0.2f;
        const float SecondsOfWarning = 1.5f;
        const float BlinksPerSecond = 4f;
        const float ShareOfBlinkHidden = 0.4f;

        [SerializeField, Tooltip("At the tail of the Vehicle")] Transform[] flames;
        [SerializeField] Transform bubble;

        PowerUps powerUps;
        Vehicle vehicle;
        Vector3 bubbleSize;
        float sizeShown;

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            vehicle = GetComponent<Vehicle>();
            bubbleSize = bubble.localScale;
            LateUpdate();
        }

        void LateUpdate()
        {
            var state = powerUps.State;
            for (var i = 0; i < flames.Length; i++)
            {
                flames[i].gameObject.SetActive(state.HasTurbo && !vehicle.Model.IsElectric);
                var length = 1f - ShareOfFlicker * Mathf.PerlinNoise(Time.time * FlickersPerSecond, i * 10f);
                flames[i].localScale = new Vector3(1f, 1f, length);
            }

            sizeShown = Mathf.MoveTowards(sizeShown, state.IsShielded ? 1f : 0f, Time.deltaTime / SecondsToAppear);
            // Blinks before it is gone, so that nobody relies on it for too long.
            var isEnding = state.IsShielded && state.SecondsLeftOfShield < SecondsOfWarning;
            bubble.gameObject.SetActive(sizeShown > 0f && !(isEnding && Mathf.Repeat(state.SecondsLeftOfShield * BlinksPerSecond, 1f) < ShareOfBlinkHidden));
            bubble.localScale = bubbleSize * sizeShown;
        }
    }
}
