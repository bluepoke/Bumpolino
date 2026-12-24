using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives every Vehicle in the Race a colour of its own.</summary>
    [RequireComponent(typeof(Race))]
    public sealed class VehicleColours : MonoBehaviour
    {
        void OnEnable() => GetComponent<Race>().Entered += Paint;

        void OnDisable() => GetComponent<Race>().Entered -= Paint;

        static void Paint(Vehicle vehicle, int place) => vehicle.GetComponent<VehiclePaint>().Paint(place);
    }
}
