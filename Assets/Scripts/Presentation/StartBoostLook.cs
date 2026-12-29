using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the front of a Vehicle rise around its rear wheels for a moment when a Start Boost pushes it off. Purely visual.</summary>
    // After the wheels have been placed on the ground, and before anything that needs to know where all parts are.
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Vehicle), typeof(WheelVisuals))]
    public sealed class StartBoostLook : MonoBehaviour
    {
        const float HighestAngle = 17f;
        const float SecondsToRise = 0.2f;
        const float SecondsToSink = 0.7f;

        [SerializeField, Tooltip("Everything but the wheels")] Transform look;
        [SerializeField] Transform[] frontWheels;
        [SerializeField] Transform[] rearWheels;

        Vehicle vehicle;
        float seconds;

        void Awake() => vehicle = GetComponent<Vehicle>();

        void LateUpdate()
        {
            // The moment for it begins before the light is green.
            seconds = vehicle.IsBoosted && !vehicle.IsHeld ? seconds + Time.deltaTime : 0f;
            var share = vehicle.IsDriverless ? 0f : ShareOfRise(seconds);
            var axle = (rearWheels[0].localPosition + rearWheels[1].localPosition) / 2f;
            var rise = Quaternion.Euler(-HighestAngle * share, 0f, 0f);
            look.SetLocalPositionAndRotation(axle - rise * axle, rise);
            foreach (var wheel in frontWheels) wheel.localPosition = axle + rise * (wheel.localPosition - axle);
        }

        /// <summary>Up with a jerk and gently down again, from 0 to 1 and back.</summary>
        static float ShareOfRise(float seconds) => seconds < SecondsToRise
            ? Mathf.SmoothStep(0f, 1f, seconds / SecondsToRise)
            : Mathf.SmoothStep(1f, 0f, (seconds - SecondsToRise) / SecondsToSink);
    }
}
