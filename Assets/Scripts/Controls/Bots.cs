using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Lets Bots take the places that are still free when the first red light goes on.</summary>
    public sealed class Bots : MonoBehaviour
    {
        [SerializeField] Race race;
        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField] VehicleModels models;
        [SerializeField] BotLevel level = BotLevel.Medium;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        int firstModel;

        public BotLevel Level { get => level; set => level = value; }

        public IReadOnlyList<Vehicle> Vehicles => vehicles;

        void FixedUpdate()
        {
            if (race.Clock.Phase != RacePhase.Lights) return;
            while (race.HasRoom) Add();
        }

        void Add()
        {
            // The front of the grid does not always look the same.
            if (vehicles.Count == 0) firstModel = Random.Range(0, models.All.Count);
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.Model = models.All[(firstModel + vehicles.Count) % models.All.Count];
            // They do not know yet how to refuel.
            race.Enter(vehicle, usesFuel: false);
            vehicle.GetComponent<PlayerControls>().DriveWith(new Bot(vehicle, race.Track, level, Random.Range(0, int.MaxValue), () => race.NextCheckpointOf(vehicle)));
            vehicles.Add(vehicle);
        }
    }
}
