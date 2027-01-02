using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>
    /// Keeps the points in a series of Races, one on every Track, or of Derbies, one in every Arena, and what is counted for the Awards. Whoever is gone for
    /// some Races keeps theirs until they return.
    /// </summary>
    public sealed class Cup
    {
        static readonly int[] PointsByPosition = { 10, 8, 6, 5, 4, 3, 2, 1 };

        readonly Dictionary<string, int> points = new Dictionary<string, int>();
        readonly Dictionary<string, AwardCounts> counts = new Dictionary<string, AwardCounts>();
        // Only of those who took part in it.
        Dictionary<string, int> lastPositions = new Dictionary<string, int>();
        int racesDone;
        BotNames botNames;

        /// <summary>The Tracks or the Arenas, in the order in which it leads over them.</summary>
        public readonly IReadOnlyList<string> Venues;

        /// <summary>Decides everything that is random in this Cup.</summary>
        public readonly int Lot;

        public Cup(IReadOnlyList<string> venues, int lot) => (Venues, Lot) = (venues, lot);

        /// <summary>Whether every Race or Derby has been counted.</summary>
        public bool IsOver => racesDone == Venues.Count;

        /// <summary>That of the Race or Derby which has not been counted yet.</summary>
        public CupStage Stage => new CupStage(racesDone + 1, Venues.Count);

        /// <summary>That of the Race or Derby which has not been counted yet.</summary>
        public string Venue => Venues[racesDone];

        /// <param name="position">From 1.</param>
        public static int PointsFor(int position) => position <= PointsByPosition.Length ? PointsByPosition[position - 1] : 0;

        /// <summary>The overall standings after a Race, in which that Race decides ties. Counts through the given ones from 0.</summary>
        /// <param name="racers">The points from before the Race, and the position in it.</param>
        /// <returns>With the points from this Race.</returns>
        public static IReadOnlyList<(int racer, int points)> Order(IReadOnlyList<(int pointsBefore, int position)> racers) =>
            racers.Select((racer, i) => (racer: i, points: racer.pointsBefore + PointsFor(racer.position)))
                .OrderByDescending(entry => entry.points)
                .ThenBy(entry => racers[entry.racer].position)
                .ToArray();

        /// <summary>
        /// Says where everybody starts in the next Race: at random in the first one, and then from the last in the overall
        /// standings to the first.
        /// </summary>
        /// <param name="racers">All who take part.</param>
        /// <returns>In the same order.</returns>
        public IReadOnlyList<CupEntrant> LineUp(IReadOnlyList<string> racers)
        {
            var random = new Random(Lot);
            var draws = racers.Select(_ => random.Next()).ToArray();
            var grid = Enumerable.Range(0, racers.Count);
            grid = racesDone == 0
                ? grid.OrderBy(i => draws[i])
                : grid.OrderBy(i => PointsOf(racers[i])).ThenByDescending(i => lastPositions.TryGetValue(racers[i], out var position) ? position : int.MaxValue);
            var places = grid.ToList();
            return racers.Select((racer, i) => new CupEntrant(racer, places.IndexOf(i), PointsOf(racer), counts.TryGetValue(racer, out var counted) ? counted : default)).ToArray();
        }

        /// <summary>What the Bots are called in every Race or Derby. Drawn only the first time, so later it does not matter what is given.</summary>
        /// <param name="known">All names that there are.</param>
        /// <param name="players">The Player Names of those who take part.</param>
        public BotNames NameBots(IEnumerable<string> known, IEnumerable<string> players) => botNames ??= new BotNames(known, Lot, players);

        /// <summary>Gives everybody their points.</summary>
        /// <param name="racers">From the first to the last.</param>
        /// <param name="countsSoFar">What was counted for the Award of each, in this Race and all before it.</param>
        public void CountRace(IReadOnlyList<string> racers, IReadOnlyList<AwardCounts> countsSoFar = null)
        {
            lastPositions = new Dictionary<string, int>();
            for (var i = 0; i < racers.Count; i++)
            {
                points[racers[i]] = PointsOf(racers[i]) + PointsFor(i + 1);
                lastPositions[racers[i]] = i + 1;
                if (countsSoFar != null) counts[racers[i]] = countsSoFar[i];
            }
            racesDone++;
        }

        int PointsOf(string racer) => points.TryGetValue(racer, out var sum) ? sum : 0;
    }
}
