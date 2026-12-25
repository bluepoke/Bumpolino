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
        [SerializeField] BotLevel level = BotLevel.Medium;

        readonly List<Vehicle> vehicles = new List<Vehicle>();

        public BotLevel Level { get => level; set => level = value; }

        public IReadOnlyList<Vehicle> Vehicles => vehicles;

        void FixedUpdate()
        {
            if (race.Clock.Phase != RacePhase.Lights) return;
            while (race.HasRoom) Add();
        }

        void Add()
        {
            var vehicle = Instantiate(vehiclePrefab);
            // They do not know yet how to refuel.
            race.Enter(vehicle, usesFuel: false);
            vehicle.GetComponent<PlayerControls>().DriveWith(new Bot(vehicle, race.Track, level, Random.Range(0, int.MaxValue), () => race.NextCheckpointOf(vehicle)));
            vehicles.Add(vehicle);
        }
    }
}
