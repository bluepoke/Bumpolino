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
        VehicleModel nextModel;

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
            if (!nextModel) nextModel = models.All[Random.Range(0, models.All.Count)];
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.Model = nextModel;
            nextModel = models.After(nextModel, 1);
            // They do not know yet how to refuel and to use Power-Ups.
            race.Enter(vehicle, usesFuel: false);
            vehicle.GetComponent<PowerUps>().CanCollect = false;
            vehicle.GetComponent<PlayerControls>().DriveWith(new Bot(vehicle, race.Track, level, Random.Range(0, int.MaxValue), () => race.NextCheckpointOf(vehicle)));
            vehicles.Add(vehicle);
        }
    }
}
