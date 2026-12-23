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
        [SerializeField] float wheelRadius = 0.45f;

        float rollAngle;
        float steerAngle;

        void LateUpdate()
        {
            rollAngle = Mathf.Repeat(rollAngle + vehicle.ForwardSpeed / wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            steerAngle = Mathf.MoveTowards(steerAngle, vehicle.Steer * MaxSteerAngle, SteerDegreesPerSecond * Time.deltaTime);

            for (var i = 0; i < wheels.Length; i++)
            {
                wheels[i].localPosition = vehicle.WheelContactPoint(i) + Vector3.up * wheelRadius;
                wheels[i].localRotation = Quaternion.Euler(rollAngle, i < 2 ? steerAngle : 0f, 0f);
            }
        }
    }
}
