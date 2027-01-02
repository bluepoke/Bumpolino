using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Lets Players on all PCs and Bots into a Race or a Derby. Only for the Host.</summary>
    sealed class NetworkGrid
    {
        readonly Contest race;
        readonly NetworkVehicle vehiclePrefab;
        readonly VehicleModels models;

        public NetworkGrid(Contest race, NetworkVehicle vehiclePrefab, VehicleModels models)
        {
            this.race = race;
            this.vehiclePrefab = vehiclePrefab;
            this.models = models;
        }

        /// <param name="everybody">All in the Lobby. Their places there are the numbers by which they are called.</param>
        /// <param name="racing">The PCs that take part.</param>
        /// <param name="bots">How well the Bots drive that fill the free places. Null if there are none.</param>
        /// <param name="cup">The one that the Race belongs to, or null.</param>
        /// <param name="idsOfPCs">By which the Cup recognises them.</param>
        public void Fill(IReadOnlyList<LobbyPlayer> everybody, ICollection<int> racing, BotChoice? bots, Cup cup, IReadOnlyDictionary<int, string> idsOfPCs)
        {
            var players = Enumerable.Range(0, everybody.Count).Where(i => racing.Contains(everybody[i].PC)).ToArray();
            var grid = cup == null ? null : new CupGrid(cup, players.Select(i => CupGrid.RacerAt(idsOfPCs[everybody[i].PC], NumberAtPC(i))), bots != null);
            for (var i = 0; i < players.Length; i++) LetInPlayer(players[i], grid?.Players[i]);
            if (bots is { } choice) FillWithBots(new BotLevels(choice, cup?.Lot), grid);

            int NumberAtPC(int i) => everybody.Take(i).Count(other => other.PC == everybody[i].PC);

            void LetInPlayer(int number, CupEntrant? entrant)
            {
                var player = everybody[number];
                var vehicle = Add(models.Numbered(player.Model), player.Marker, number + 1, entrant, player.Name, player.Team, player.PC);
                var numberAtPC = NumberAtPC(number);
                vehicle.Assign(player.Marker, new NetworkId { Value = player.PC }, numberAtPC);
                vehicle.AllowStandIn(() => NewBot(vehicle.GetComponent<Vehicle>(), BotLevels.OfStandIn(bots)));
            }
        }

        /// <param name="grid">Only in a Cup.</param>
        void FillWithBots(BotLevels levels, CupGrid grid)
        {
            // The front of the grid does not always look the same.
            var model = models.All[Random.Range(0, models.All.Count)];
            var names = BotNames.Draw(grid?.Cup, Texts.BotNames, race.Standings.Select(race.NameOf));
            for (var number = 0; race.HasRoom; number++)
            {
                var vehicle = Add(grid?.ModelOfBot(number, models) ?? model, null, null, grid?.Bots[number], names.Of(number));
                var driven = vehicle.GetComponent<Vehicle>();
                vehicle.AssignToBot(race.MarkerOf(driven), NewBot(driven, levels.Of(number)));
                model = models.After(model, 1);
            }
        }

        IVehicleControls NewBot(Vehicle vehicle, BotLevel level) => race.NewBot(vehicle, level, Random.Range(0, int.MaxValue));

        NetworkVehicle Add(VehicleModel model, int? marker, int? playerNumber, CupEntrant? entrant, string name, Team? team = null, int pc = 0)
        {
            var vehicle = Object.Instantiate(vehiclePrefab);
            var driven = vehicle.GetComponent<Vehicle>();
            driven.Model = model;
            race.Enter(driven, marker, playerNumber, entrant, name, team, pc);
            vehicle.DescribeForRace(playerNumber, name, entrant?.Points ?? 0);
            return vehicle;
        }
    }
}
