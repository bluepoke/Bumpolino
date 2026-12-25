using System.Collections.Generic;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the chosen Vehicles side by side in the menu, each above the choice of its Player.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class VehicleShow : MonoBehaviour
    {
        const float RideHeight = 0.75f;
        const float HeightOnScreen = 0.5f;
        const float TurnedTowardsCamera = 155f;
        const float SwayAngle = 25f;
        const float SwaysPerSecond = 0.12f;

        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField, Range(10f, 100f), Tooltip("Degrees, whatever the shape of the screen")] float widthOfView = 54f;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        Camera view;

        void Awake() => view = GetComponent<Camera>();

        public void Display(IReadOnlyList<PlayerChoice> players)
        {
            view.fieldOfView = Camera.HorizontalToVerticalFieldOfView(widthOfView, view.aspect);
            while (vehicles.Count < players.Count) vehicles.Add(PutUp());
            for (var i = 0; i < vehicles.Count; i++)
            {
                vehicles[i].gameObject.SetActive(i < players.Count);
                if (i < players.Count) Display(vehicles[i], i, players[i]);
            }
        }

        void Display(Vehicle vehicle, int place, PlayerChoice player)
        {
            if (vehicle.Model != player.Model) vehicle.Model = player.Model;
            vehicle.GetComponent<MarkerBearer>().Wear(player.Marker);
            var ray = view.ViewportPointToRay(new Vector3((place + 0.5f) / LocalPlayers.MostPlayers, HeightOnScreen));
            var ground = ray.GetPoint(-ray.origin.y / ray.direction.y);
            var turn = TurnedTowardsCamera + Mathf.Sin(Time.time * SwaysPerSecond * 2f * Mathf.PI + place) * SwayAngle;
            vehicle.transform.SetPositionAndRotation(ground + Vector3.up * RideHeight, Quaternion.Euler(0f, turn, 0f));
        }

        Vehicle PutUp()
        {
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.GetComponent<PlayerControls>().enabled = false;
            vehicle.GetComponent<Rigidbody>().isKinematic = true;
            // It asks where the wheels touch the ground, which only a Vehicle that drives knows.
            vehicle.GetComponent<WheelVisuals>().enabled = false;
            return vehicle;
        }
    }
}
