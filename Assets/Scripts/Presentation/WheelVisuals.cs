using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the wheels follow the ground, roll and turn in. Purely visual.</summary>
    public sealed class WheelVisuals : MonoBehaviour
    {
        const float MaxSteerAngle = 28f;
        const float SteerDegreesPerSecond = 200f;

        [SerializeField] Vehicle vehicle;
        [SerializeField, Tooltip("Front left, front right, rear left, rear right")] Transform[] wheels;

        /// <summary>In m.</summary>
        public float WheelRadius { get; set; }

        float rollAngle;
        float steerAngle;

        void LateUpdate()
        {
            rollAngle = Mathf.Repeat(rollAngle + vehicle.ForwardSpeed / (WheelRadius * vehicle.Size) * Mathf.Rad2Deg * Time.deltaTime, 360f);
            steerAngle = Mathf.MoveTowards(steerAngle, vehicle.Steer * MaxSteerAngle, SteerDegreesPerSecond * Time.deltaTime);

            for (var i = 0; i < wheels.Length; i++)
            {
                wheels[i].localPosition = vehicle.WheelContactPoint(i) + Vector3.up * WheelRadius;
                wheels[i].localRotation = Quaternion.Euler(rollAngle, i < 2 ? steerAngle : 0f, 0f);
            }
        }
    }
}
