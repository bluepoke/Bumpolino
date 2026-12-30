using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows how a Vehicle is thrown out of a Knockout: its Driver flies upwards with the seat, out of the picture, and the
    /// Vehicle is gone. The puff of smoke around it comes from the exhaust fumes. Purely visual.
    /// </summary>
    // After all others that move or show parts of a Vehicle, and before anything that draws them once more.
    [DefaultExecutionOrder(90)]
    [RequireComponent(typeof(Vehicle), typeof(EjectedDriver))]
    public sealed class EjectorSeat : MonoBehaviour
    {
        const float SecondsOfFlight = 2f;

        // Until the smoke hides it.
        const float SecondsToSeeVehicle = 0.08f;

        // m/s and m/s²
        const float SpeedAtFirst = 9f;
        const float Acceleration = 20f;

        const float TurnsPerSecond = 0.6f;
        const float SwayAngle = 8f;
        const float SwaysPerSecond = 1.7f;
        const float FlickersPerSecond = 22f;

        [SerializeField, Tooltip("Has the seat beneath")] Transform driver;
        [SerializeField, Tooltip("Only shown on the way up")] GameObject seat;
        [SerializeField, Tooltip("Beneath the seat")] Transform flame;

        Vehicle vehicle;
        Renderer[] ofVehicle;
        Light[] lights;

        /// <summary>Whether the Driver is on the way up.</summary>
        public bool IsFlying => vehicle.SecondsOut < SecondsOfFlight;

        /// <summary>Where its smoke comes from.</summary>
        public Vector3 Rocket => flame.position;

        void Awake() => vehicle = GetComponent<Vehicle>();

        void LateUpdate()
        {
            if (vehicle.IsOut) Show(vehicle.SecondsOut.Value);
            else if (ofVehicle != null)
            {
                // It was not out after all, as this PC had thought.
                Hide(false, false);
                seat.SetActive(false);
                ofVehicle = null;
            }
        }

        void Show(float seconds)
        {
            // Some of them are only made when they are needed.
            ofVehicle ??= GetComponentsInChildren<Renderer>(true);
            lights ??= GetComponentsInChildren<Light>(true);
            Hide(seconds >= SecondsToSeeVehicle, !IsFlying);
            seat.SetActive(IsFlying);
            if (!IsFlying) return;
            var sway = Quaternion.Euler(SwayAngle * Mathf.Sin(seconds * SwaysPerSecond * 2f * Mathf.PI), 0f, SwayAngle * Mathf.Cos(seconds * SwaysPerSecond * 2f * Mathf.PI));
            driver.SetPositionAndRotation(driver.position + Vector3.up * (seconds * (SpeedAtFirst + Acceleration * seconds / 2f)),
                sway * Quaternion.Euler(0f, transform.eulerAngles.y + 360f * TurnsPerSecond * seconds, 0f));
            flame.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.8f, 1.3f, Mathf.PerlinNoise1D(Time.time * FlickersPerSecond)));
        }

        void Hide(bool isVehicleHidden, bool isDriverHidden)
        {
            foreach (var part in ofVehicle)
                if (part) part.forceRenderingOff = part.transform.IsChildOf(driver) ? isDriverHidden : isVehicleHidden;
            foreach (var light in lights) light.enabled = !isVehicleHidden;
        }
    }
}
