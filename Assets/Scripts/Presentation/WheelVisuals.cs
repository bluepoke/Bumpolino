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

        float[] rollAngles;
        float steerAngle;

        void Awake() => rollAngles = new float[wheels.Length];

        void LateUpdate()
        {
            steerAngle = Mathf.MoveTowards(steerAngle, vehicle.Steer * MaxSteerAngle, SteerDegreesPerSecond * Time.deltaTime);

            for (var i = 0; i < wheels.Length; i++)
            {
                var radius = vehicle.Model.WheelRadiusOf(i);
                rollAngles[i] = Mathf.Repeat(rollAngles[i] + vehicle.ForwardSpeed / (radius * vehicle.Size) * Mathf.Rad2Deg * Time.deltaTime, 360f);
                wheels[i].localPosition = vehicle.WheelContactPoint(i) + Vector3.up * radius;
                wheels[i].localRotation = Quaternion.Euler(rollAngles[i], i < 2 ? steerAngle : 0f, 0f);
            }
        }
    }
}
