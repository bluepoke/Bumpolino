using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives a Vehicle the shape of its Vehicle Model.</summary>
    [RequireComponent(typeof(Vehicle), typeof(MarkerBearer))]
    public sealed class VehicleLook : MonoBehaviour
    {
        [SerializeField, Tooltip("In the same order as in the Vehicle Models")] MeshFilter[] parts;
        [SerializeField, Tooltip("Front left, front right, rear left, rear right")] MeshFilter[] tyres;
        [SerializeField, Tooltip("In the same order")] MeshFilter[] rims;
        [SerializeField, Tooltip("On the left, on the right")] MeshFilter[] blueLights;
        [SerializeField, Tooltip("One for each colour")] MeshFilter[] colouredLights;
        [SerializeField] MeshFilter whiteParts;
        [SerializeField] Renderer roof;
        [SerializeField] Transform driver;
        [SerializeField, Tooltip("On the roof of the ice cream van")] GameObject iceCreamCone;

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
            for (var i = 0; i < tyres.Length; i++) tyres[i].sharedMesh = model.TyreOf(i);
            for (var i = 0; i < rims.Length; i++) rims[i].sharedMesh = model.RimOf(i);
            for (var i = 0; i < blueLights.Length; i++) blueLights[i].sharedMesh = model.BlueLightsOn(i);
            for (var i = 0; i < colouredLights.Length; i++) colouredLights[i].sharedMesh = model.ColouredLightsOf(i);
            whiteParts.sharedMesh = model.WhiteParts;
            roof.sharedMaterial = model.Roof;
            driver.localPosition = model.DriverPlace;
            iceCreamCone.SetActive(model.HasIceCreamCone);
            GetComponent<MarkerBearer>().Paint = model.Paint;
        }
    }
}
