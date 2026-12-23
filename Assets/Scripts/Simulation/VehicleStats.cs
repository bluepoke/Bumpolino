using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>The four values in which Vehicles differ.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Vehicle Stats")]
    public sealed class VehicleStats : ScriptableObject
    {
        [Tooltip("m/s"), Min(1f)] public float topSpeed = 20f;
        [Tooltip("m/s²"), Min(1f)] public float acceleration = 14f;
        [Tooltip("Sideways m/s² the tyres can hold before the Vehicle drifts"), Min(1f)] public float grip = 28f;
        [Tooltip("kg. Heavy Vehicles turn in more slowly and push others harder"), Min(100f)] public float weight = 1000f;
    }
}
