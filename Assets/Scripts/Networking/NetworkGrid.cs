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
        /// <param name="bots">How well the Bots drive that fill the free places. Null if there are none.</param>
        /// <param name="standIns">How well those drive that take over from a PC that is gone.</param>
        /// <param name="cup">The one that the Race belongs to, or null.</param>
        /// <param name="idsOfPCs">By which the Cup recognises them.</param>
        public void Fill(IReadOnlyList<LobbyPlayer> everybody, ICollection<int> racing, BotLevel? bots, BotLevel standIns, Cup cup, IReadOnlyDictionary<int, string> idsOfPCs)
        {
            var players = Enumerable.Range(0, everybody.Count).Where(i => racing.Contains(everybody[i].PC)).ToArray();
            var grid = cup == null ? null : new CupGrid(cup, players.Select(i => CupGrid.RacerAt(idsOfPCs[everybody[i].PC], NumberAtPC(i))), bots != null);
            for (var i = 0; i < players.Length; i++) LetInPlayer(players[i], grid?.Players[i]);
            if (bots is { } level) FillWithBots(level, grid);

            int NumberAtPC(int i) => everybody.Take(i).Count(other => other.PC == everybody[i].PC);

            void LetInPlayer(int number, CupEntrant? entrant)
            {
                var player = everybody[number];
                var vehicle = Add(models.Numbered(player.Model), player.Marker, number + 1, entrant, player.Name);
                var numberAtPC = NumberAtPC(number);
                vehicle.Assign(player.Marker, new NetworkId { Value = player.PC }, numberAtPC);
                vehicle.AllowStandIn(() => NewBot(vehicle.GetComponent<Vehicle>(), standIns));
            }
        }

        /// <param name="grid">Only in a Cup.</param>
        void FillWithBots(BotLevel level, CupGrid grid)
        {
            // The front of the grid does not always look the same.
            var model = models.All[Random.Range(0, models.All.Count)];
            for (var number = 0; race.HasRoom; number++)
            {
                var vehicle = Add(grid?.ModelOfBot(number, models) ?? model, null, null, grid?.Bots[number]);
                var driven = vehicle.GetComponent<Vehicle>();
                vehicle.AssignToBot(race.MarkerOf(driven), NewBot(driven, level));
                model = models.After(model, 1);
            }
        }

        Bot NewBot(Vehicle vehicle, BotLevel level) => new Bot(vehicle, race.Track, level, Random.Range(0, int.MaxValue), race);

        NetworkVehicle Add(VehicleModel model, int? marker, int? playerNumber, CupEntrant? entrant, string playerName = "")
        {
            var vehicle = Object.Instantiate(vehiclePrefab);
            var driven = vehicle.GetComponent<Vehicle>();
            driven.Model = model;
            race.Enter(driven, marker, playerNumber, entrant, playerName);
            vehicle.DescribeForRace(playerNumber, playerName, entrant?.Points ?? 0);
            return vehicle;
        }
    }
}
