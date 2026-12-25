using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a pump symbol blink above the Vehicle while it is low on fuel. Once the tank is empty, the Fuel Ring says so.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class FuelWarning : MonoBehaviour
    {
        const float SymbolHeight = 2f;
        const float SymbolAbove = 1.4f;

        [SerializeField] Transform symbol;

        Vehicle vehicle;
        SwearingDriver driver;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            driver = GetComponent<SwearingDriver>();
        }

        void LateUpdate()
        {
            // The speech bubble is at the same place.
            symbol.gameObject.SetActive(vehicle.IsLowOnFuel && !vehicle.IsLimping && FuelBlink.IsLit && !(driver && driver.IsSwearing));
            if (!symbol.gameObject.activeSelf || !Camera.main) return;
            var view = Camera.main.transform;
            symbol.SetPositionAndRotation(transform.position + Vector3.up * SymbolHeight + view.up * SymbolAbove, view.rotation);
        }
    }
}
