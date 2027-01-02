using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;

namespace Bumpolino.Controls
{
    /// <summary>Where the Players and the Bots start in a Race of a Cup, and which Vehicle Models the Bots keep all the time.</summary>
    public sealed class CupGrid
    {
        readonly Cup cup;

        /// <summary>That of the Cup, which decides everything that the Bots keep.</summary>
        public int Lot => cup.Lot;

        public readonly IReadOnlyList<CupEntrant> Players;
        public readonly IReadOnlyList<CupEntrant> Bots;

        /// <param name="players">By what the Cup recognises them, from <see cref="RacerAt"/>.</param>
        /// <param name="hasBots">Whether Bots fill the free places.</param>
        public CupGrid(Cup cup, IEnumerable<string> players, bool hasBots)
        {
            this.cup = cup;
            var racers = players.ToArray();
            var bots = hasBots ? Enumerable.Range(0, Race.StartPlaces - racers.Length).Select(number => $"Bot {number}") : new string[0];
            var all = cup.LineUp(racers.Concat(bots).ToArray());
            Players = all.Take(racers.Length).ToArray();
            Bots = all.Skip(racers.Length).ToArray();
        }

        /// <param name="number">Counts from 0 through the Players on this PC.</param>
        /// <returns>The same in every Race, whoever else takes part.</returns>
        public static string RacerAt(string pc, int number) => $"Player {number} {pc}";

        /// <summary>What the Bots are called. To be asked when all Players have entered the contest.</summary>
        /// <param name="grid">Null outside a Cup. Otherwise they keep their names all through it.</param>
        public static BotNames NameBots(CupGrid grid, Contest contest)
        {
            var players = contest.Standings.Select(contest.NameOf);
            return grid?.cup.NameBots(Texts.BotNames, players) ?? new BotNames(Texts.BotNames, null, players);
        }

        /// <param name="number">Counts from 0 through the Bots.</param>
        public VehicleModel ModelOfBot(int number, VehicleModels models) => models.All[(Lot % models.All.Count + number) % models.All.Count];
    }
}
