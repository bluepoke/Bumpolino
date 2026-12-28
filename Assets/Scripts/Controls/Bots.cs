using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Lets Bots take the places that are still free when the first red light goes on, or just some of them at once.</summary>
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

        /// <summary>Null if it is not a Race of a Cup.</summary>
        public CupGrid Grid { get; set; }

        void FixedUpdate()
        {
            if (race.Clock.Phase != RacePhase.Lights) return;
            while (race.HasRoom) Add();
        }

        /// <summary>Does not wait for the red light.</summary>
        public void TakePlaces(int count)
        {
            for (var i = 0; i < count; i++) Add();
        }

        void Add()
        {
            // The front of the grid does not always look the same.
            if (!nextModel) nextModel = models.All[Random.Range(0, models.All.Count)];
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.Model = Grid?.ModelOfBot(vehicles.Count, models) ?? nextModel;
            nextModel = models.After(nextModel, 1);
            race.Enter(vehicle, entrant: Grid?.Bots[vehicles.Count]);
            vehicle.GetComponent<PlayerControls>().DriveWith(new Bot(vehicle, race.Track, level, Random.Range(0, int.MaxValue), race));
            vehicles.Add(vehicle);
        }
    }
}
