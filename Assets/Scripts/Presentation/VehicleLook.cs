using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives a Vehicle the shape of its Vehicle Model.</summary>
    [RequireComponent(typeof(Vehicle), typeof(MarkerBearer), typeof(WheelVisuals))]
    public sealed class VehicleLook : MonoBehaviour
    {
        [SerializeField, Tooltip("In the same order as in the Vehicle Models")] MeshFilter[] parts;
        [SerializeField] MeshFilter[] tyres;
        [SerializeField] MeshFilter[] rims;
        [SerializeField] MeshFilter whiteParts;
        [SerializeField] Renderer roof;
        [SerializeField] Transform driver;

        Vehicle vehicle;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            vehicle.ModelChanged += ShowModel;
            ShowModel();
        }

        void OnDestroy() => vehicle.ModelChanged -= ShowModel;

        void ShowModel() => Show(vehicle.Model);

        public void Show(VehicleModel model)
        {
            for (var i = 0; i < parts.Length; i++) parts[i].sharedMesh = model.Parts[i];
            foreach (var tyre in tyres) tyre.sharedMesh = model.Tyre;
            foreach (var rim in rims) rim.sharedMesh = model.Rim;
            whiteParts.sharedMesh = model.WhiteParts;
            roof.sharedMaterial = model.Roof;
            driver.localPosition = model.DriverPlace;
            GetComponent<MarkerBearer>().Paint = model.Paint;
            GetComponent<WheelVisuals>().WheelRadius = model.WheelRadius;
        }
    }
}
