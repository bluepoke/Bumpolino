using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives every Vehicle in a Race or a Derby a Player Marker of its own.</summary>
    [RequireComponent(typeof(Contest))]
    public sealed class MarkerAssignment : MonoBehaviour
    {
        void OnEnable() => GetComponent<Contest>().Entered += Assign;

        void OnDisable() => GetComponent<Contest>().Entered -= Assign;

        static void Assign(Vehicle vehicle, int marker) => vehicle.GetComponent<MarkerBearer>().Wear(marker);
    }
}
