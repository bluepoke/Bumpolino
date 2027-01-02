using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Serialization;

namespace Bumpolino.Controls
{
    /// <summary>Lets Bots take the places that are still free when the first red light goes on, or just some of them at once.</summary>
    public sealed class Bots : MonoBehaviour
    {
        [SerializeField] Contest race;
        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField] VehicleModels models;
        [SerializeField, FormerlySerializedAs("level")] BotChoice choice = BotChoice.Medium;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        BotLevels levels;
        BotNames names;
        VehicleModel nextModel;

        /// <summary>To be set before the first one comes.</summary>
        public BotChoice Choice { get => choice; set => choice = value; }

        public IReadOnlyList<Vehicle> Vehicles => vehicles;

        /// <summary>How well those drive who are there, in the same order.</summary>
        public IEnumerable<BotLevel> Levels => vehicles.Select((_, number) => levels.Of(number));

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
            levels ??= new BotLevels(choice, Grid?.Cup.Lot);
            // All Players are there by now.
            names ??= BotNames.Draw(Grid?.Cup, Texts.BotNames, race.Standings.Select(race.NameOf));
            var vehicle = Instantiate(vehiclePrefab);
            vehicle.Model = Grid?.ModelOfBot(vehicles.Count, models) ?? nextModel;
            nextModel = models.After(nextModel, 1);
            race.Enter(vehicle, entrant: Grid?.Bots[vehicles.Count], name: names.Of(vehicles.Count));
            vehicle.GetComponent<PlayerControls>().DriveWith(race.NewBot(vehicle, levels.Of(vehicles.Count), Random.Range(0, int.MaxValue)));
            vehicles.Add(vehicle);
        }
    }
}
