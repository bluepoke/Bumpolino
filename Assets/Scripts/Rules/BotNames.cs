using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>What the Bots of a contest are called, or those of a whole Cup. No two of them have the same name.</summary>
    public sealed class BotNames
    {
        readonly string[] drawn;

        /// <param name="known">All that there are, which have to be enough for all Bots.</param>
        /// <param name="lot">Decides who gets which name. The same one always leads to the same names. Null for a new one.</param>
        /// <param name="players">The Player Names of those who take part. A Bot is only called like one of them if no other name is left.</param>
        public BotNames(IEnumerable<string> known, int? lot, IEnumerable<string> players)
        {
            var random = lot is { } seed ? new Random(seed) : new Random();
            var taken = players.ToArray();
            drawn = known.OrderBy(name => taken.Any(player => PlayerName.AreSame(player, name))).ThenBy(_ => random.Next()).ToArray();
        }

        /// <summary>New ones for a single contest, or those that the Bots have all through a Cup.</summary>
        /// <param name="cup">The one that the contest belongs to, or null.</param>
        public static BotNames Draw(Cup cup, IEnumerable<string> known, IEnumerable<string> players) => cup?.NameBots(known, players) ?? new BotNames(known, null, players);

        /// <param name="number">Counts from 0 through the Bots.</param>
        public string Of(int number) => drawn[number];
    }
}
