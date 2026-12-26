using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Lets Players on all PCs and Bots into a Race. Only for the Host.</summary>
    sealed class NetworkGrid
    {
        readonly Race race;
        readonly NetworkVehicle vehiclePrefab;
        readonly VehicleModels models;

        public NetworkGrid(Race race, NetworkVehicle vehiclePrefab, VehicleModels models)
        {
            this.race = race;
            this.vehiclePrefab = vehiclePrefab;
            this.models = models;
        }

        /// <param name="everybody">All in the Lobby. Their places there are the numbers by which they are called.</param>
        /// <param name="racing">The PCs that take part.</param>
        /// <param name="standIns">How well the Bots drive that take over from a PC that is gone.</param>
        public void LetIn(IReadOnlyList<LobbyPlayer> everybody, ICollection<int> racing, BotLevel standIns)
        {
            for (var i = 0; i < everybody.Count; i++)
            {
                var player = everybody[i];
                if (!racing.Contains(player.PC)) continue;
                var vehicle = Add(models.Numbered(player.Model), player.Marker, i + 1);
                var numberAtPC = everybody.Take(i).Count(other => other.PC == player.PC);
                vehicle.Assign(player.Marker, new NetworkId { Value = player.PC }, numberAtPC);
                vehicle.AllowStandIn(() => NewBot(vehicle.GetComponent<Vehicle>(), standIns));
            }
        }

        public void FillWithBots(BotLevel level)
        {
            // The front of the grid does not always look the same.
            var model = models.All[Random.Range(0, models.All.Count)];
            while (race.HasRoom)
            {
                var vehicle = Add(model, null, null);
                var driven = vehicle.GetComponent<Vehicle>();
                vehicle.AssignToBot(race.MarkerOf(driven), NewBot(driven, level));
                model = models.After(model, 1);
            }
        }

        Bot NewBot(Vehicle vehicle, BotLevel level) => new Bot(vehicle, race.Track, level, Random.Range(0, int.MaxValue), race);

        NetworkVehicle Add(VehicleModel model, int? marker, int? playerNumber)
        {
            var vehicle = Object.Instantiate(vehiclePrefab);
            var driven = vehicle.GetComponent<Vehicle>();
            driven.Model = model;
            race.Enter(driven, marker, playerNumber);
            vehicle.DescribeForRace(playerNumber);
            return vehicle;
        }
    }
}
