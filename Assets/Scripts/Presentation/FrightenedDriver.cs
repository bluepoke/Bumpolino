using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the Driver wave both arms wildly while there are bees, and throw them up when a scare horn sounds.</summary>
    // After the swearing and after the seat is taken, which move the same limbs.
    [DefaultExecutionOrder(15)]
    [RequireComponent(typeof(PowerUps), typeof(Ejection))]
    public sealed class FrightenedDriver : MonoBehaviour
    {
        const float SecondsToRaiseArms = 0.12f;
        const float WavesPerSecond = 4.5f;

        // Degrees around the forward axis, from hanging down.
        const float RaisedAngle = 145f;
        const float WaveAngle = 32f;
        const float WaveAngleForwards = 35f;
        const float HeadAngle = 35f;

        [SerializeField, Tooltip("Turns at the neck")] Transform head;
        [SerializeField, Tooltip("Turns at the shoulder")] Transform leftArm;
        [SerializeField, Tooltip("Turns at the shoulder. Inside the Vehicle it is hidden otherwise")] Transform rightArm;

        PowerUps powerUps;
        Ejection ejection;
        float raised;

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            ejection = GetComponent<Ejection>();
        }

        void LateUpdate()
        {
            var isFrightened = powerUps.State.HasBees || powerUps.State.IsScared;
            raised = ejection.State.IsDriverOut ? 0f : Mathf.MoveTowards(raised, isFrightened ? 1f : 0f, Time.deltaTime / SecondsToRaiseArms);
            if (raised == 0f) return;
            rightArm.gameObject.SetActive(true);
            var turns = powerUps.State.HasBees ? Time.time * WavesPerSecond * 2f * Mathf.PI : 0f;
            Raise(leftArm, -1f, turns);
            // Not at the same time as the other one.
            Raise(rightArm, 1f, turns * 1.15f + 2f);
            if (powerUps.State.HasBees) head.localRotation = Quaternion.Euler(0f, Mathf.Sin(turns * 0.6f) * HeadAngle, 0f);
        }

        void Raise(Transform arm, float side, float turns)
        {
            arm.localRotation = Quaternion.Euler(Mathf.Cos(turns) * WaveAngleForwards * raised, 0f, side * raised * (RaisedAngle + Mathf.Sin(turns) * WaveAngle));
            arm.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, raised);
        }
    }
}
