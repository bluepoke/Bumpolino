using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;

namespace Bumpolino.Controls
{
    /// <summary>Where the Players and the Bots start in a Race of a Cup, and which Vehicle Models the Bots keep all the time.</summary>
    public sealed class CupGrid
    {
        readonly int lot;

        public readonly IReadOnlyList<CupEntrant> Players;
        public readonly IReadOnlyList<CupEntrant> Bots;

        /// <param name="players">Their names from <see cref="Player"/>.</param>
        /// <param name="hasBots">Whether Bots fill the free places.</param>
        public CupGrid(Cup cup, IEnumerable<string> players, bool hasBots)
        {
            lot = cup.Lot;
            var names = players.ToArray();
            var bots = hasBots ? Enumerable.Range(0, Race.StartPlaces - names.Length).Select(number => $"Bot {number}") : new string[0];
            var all = cup.LineUp(names.Concat(bots).ToArray());
            Players = all.Take(names.Length).ToArray();
            Bots = all.Skip(names.Length).ToArray();
        }

        /// <param name="number">Counts from 0 through the Players on this PC.</param>
        /// <returns>The same in every Race, whoever else takes part.</returns>
        public static string Player(string pc, int number) => $"Player {number} {pc}";

        /// <param name="number">Counts from 0 through the Bots.</param>
        public VehicleModel ModelOfBot(int number, VehicleModels models) => models.All[(lot % models.All.Count + number) % models.All.Count];
    }
}
