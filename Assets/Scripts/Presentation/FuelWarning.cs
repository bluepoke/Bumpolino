using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a pump symbol blink above the Vehicle while it is low on fuel.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class FuelWarning : MonoBehaviour
    {
        const float BlinksPerSecond = 1.5f;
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
            var isLit = Mathf.Repeat(Time.time * BlinksPerSecond, 1f) < 0.6f;
            // The speech bubble is at the same place.
            symbol.gameObject.SetActive(vehicle.IsLowOnFuel && isLit && !(driver && driver.IsSwearing));
            if (!symbol.gameObject.activeSelf || !Camera.main) return;
            var view = Camera.main.transform;
            symbol.SetPositionAndRotation(transform.position + Vector3.up * SymbolHeight + view.up * SymbolAbove, view.rotation);
        }
    }
}
