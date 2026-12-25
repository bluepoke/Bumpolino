using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives every Vehicle in the Race a Player Marker of its own.</summary>
    [RequireComponent(typeof(Race))]
    public sealed class MarkerAssignment : MonoBehaviour
    {
        void OnEnable() => GetComponent<Race>().Entered += Assign;

        void OnDisable() => GetComponent<Race>().Entered -= Assign;

        static void Assign(Vehicle vehicle, int marker) => vehicle.GetComponent<MarkerBearer>().Wear(marker);
    }
}
