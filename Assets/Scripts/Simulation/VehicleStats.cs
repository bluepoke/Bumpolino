using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>The values in which Vehicles differ.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Vehicle Stats")]
    public sealed class VehicleStats : ScriptableObject
    {
        [Tooltip("m/s"), Min(1f)] public float topSpeed = 26f;
        [Tooltip("m/s²"), Min(1f)] public float acceleration = 20f;
        [Tooltip("Sideways m/s² the tyres can hold before the Vehicle drifts"), Min(8f)] public float grip = 42f;
        [Tooltip("kg. Heavy Vehicles turn in more slowly and push others harder"), Min(100f)] public float weight = 1000f;
        [Tooltip("How quickly it turns in, compared to others of its weight"), Min(0.1f)] public float agility = 1f;
        [Tooltip("Share of the top speed that is left beside the road"), Range(0.3f, 1f)] public float roughGround = 0.5f;
    }
}
