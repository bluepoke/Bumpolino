using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Simulation
{
    /// <summary>Gives each Bot of a game its level. If they are mixed, every three Bots in a row are one of each, in random order.</summary>
    public sealed class BotLevels
    {
        // Also in a game without Bots of its own.
        const BotLevel StandInsUnlessAllAreAlike = BotLevel.Medium;

        static readonly BotLevel[] All = { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard };

        readonly BotChoice choice;
        readonly Random random;
        readonly List<BotLevel> drawn = new List<BotLevel>();

        /// <param name="lot">Decides who gets which level. The same one always leads to the same levels. Null for a new one.</param>
        public BotLevels(BotChoice choice, int? lot)
        {
            this.choice = choice;
            random = lot is { } seed ? new Random(seed) : new Random();
            // The Cup draws the grid with the first numbers of the same lot, which must not give away the levels.
            for (var i = 0; i < Race.StartPlaces; i++) random.Next();
        }

        /// <param name="number">Counts from 0 through the Bots.</param>
        public BotLevel Of(int number)
        {
            if (choice != BotChoice.Mixed) return (BotLevel)choice;
            while (drawn.Count <= number) drawn.AddRange(All.OrderBy(_ => random.Next()));
            return drawn[number];
        }

        /// <summary>That of a Bot that takes over from a Player whose PC is gone.</summary>
        /// <param name="choice">Null if there are no other Bots.</param>
        public static BotLevel OfStandIn(BotChoice? choice) => choice is null or BotChoice.Mixed ? StandInsUnlessAllAreAlike : (BotLevel)choice;
    }
}
