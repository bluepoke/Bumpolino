using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Decides who gets which Award. The same numbers always lead to the same Awards.</summary>
    public static class AwardRules
    {
        const float KilometresPerHour = 3.6f;

        /// <summary>Caused and taken together.</summary>
        const float UsualBumps = 8f;

        /// <summary>
        /// All that are given only once. What is usual is about as much as a Player has in a single Race, so that Bumps
        /// can be compared with seconds.
        /// </summary>
        static readonly (Award award, Func<AwardCounts, int> number, float usual)[] Kinds =
        {
            (Award.BatteringRam, counts => counts.BumpsCaused, 4f),
            (Award.ChampionSwearer, counts => counts.BumpsTaken, 4f),
            (Award.WreckingBall, counts => counts.CrashesCaused, 1f),
            (Award.CrashTestDummy, counts => counts.Ejections, 2f),
            (Award.Collector, counts => counts.PowerUpsUsed, 4f),
            (Award.FlightCaptain, counts => (int)Math.Round(counts.HardestJolt * KilometresPerHour), 80f),
            (Award.ThirstyTank, counts => (int)counts.SecondsLimping, 8f),
            (Award.Bather, counts => (int)counts.SecondsInWater, 8f),
            (Award.OffRoader, counts => (int)counts.SecondsBesideRoad, 20f),
            (Award.LostSoul, counts => counts.CheckpointsMissed, 2f),
            (Award.TomatoThrower, counts => counts.DriversHit, 2f),
            (Award.TopScorer, counts => counts.Goals, 1f),
            (Award.BrickWall, counts => counts.ShotsStopped, 2f),
            (Award.OwnGoalHero, counts => counts.OwnGoals, 0.5f)
        };

        /// <summary>
        /// Goes from whoever stands out the most to whoever stands out the least. First come those who really have the most
        /// of something, and then the others get what is left. Whoever has nothing of that is a Clean Driver.
        /// </summary>
        /// <param name="players">All Players, without the Bots. The first of them wins a tie.</param>
        /// <returns>One for each of them, in the same order.</returns>
        public static IReadOnlyList<GivenAward> Give(IReadOnlyList<AwardCounts> players)
        {
            var given = new GivenAward[players.Count];
            var taken = new HashSet<Award>();
            var claims = Kinds.SelectMany(kind => ClaimsFor(kind.award, players.Select(kind.number).ToArray(), kind.usual)).Concat(ClaimsOfCleanDrivers(players));
            // Keeps the order of the Awards and of the Players in a tie.
            foreach (var claim in claims.OrderByDescending(claim => claim.HasMost).ThenByDescending(claim => claim.Lead))
            {
                if (given[claim.Player].Award != Award.None || taken.Contains(claim.Given.Award)) continue;
                given[claim.Player] = claim.Given;
                if (claim.Given.Award != Award.CleanDriver) taken.Add(claim.Given.Award);
            }
            for (var i = 0; i < given.Length; i++)
                if (given[i].Award == Award.None) given[i] = new GivenAward(Award.CleanDriver, BumpsOf(players[i]));
            return given;
        }

        /// <summary>Everybody who has any of it.</summary>
        static IEnumerable<Claim> ClaimsFor(Award award, int[] numbers, float usual) =>
            from i in Enumerable.Range(0, numbers.Length)
            where numbers[i] > 0
            select new Claim(i, new GivenAward(award, numbers[i]), numbers[i] == numbers.Max(), numbers[i] / ((AverageOfOthers(numbers, i) ?? 0f) + usual));

        /// <summary>Those with the fewest Bumps, unless nobody has any.</summary>
        static IEnumerable<Claim> ClaimsOfCleanDrivers(IReadOnlyList<AwardCounts> players)
        {
            var bumps = players.Select(BumpsOf).ToArray();
            return from i in Enumerable.Range(0, bumps.Length)
                let others = AverageOfOthers(bumps, i) ?? UsualBumps
                where bumps[i] == bumps.Min() && others > 0f
                select new Claim(i, new GivenAward(Award.CleanDriver, bumps[i]), true, others / (bumps[i] + UsualBumps));
        }

        static int BumpsOf(AwardCounts counts) => counts.BumpsCaused + counts.BumpsTaken;

        /// <summary>Null for a single Player.</summary>
        static float? AverageOfOthers(int[] numbers, int own) => numbers.Length > 1 ? (numbers.Sum() - numbers[own]) / (numbers.Length - 1f) : (float?)null;

        /// <summary>What a Player could get an Award for.</summary>
        readonly struct Claim
        {
            /// <summary>Counts from 0 through all of them.</summary>
            public readonly int Player;

            public readonly GivenAward Given;

            /// <summary>Whether nobody has more of it, or fewer Bumps.</summary>
            public readonly bool HasMost;

            /// <summary>How far they stand out from the others.</summary>
            public readonly float Lead;

            public Claim(int player, GivenAward given, bool hasMost, float lead) => (Player, Given, HasMost, Lead) = (player, given, hasMost, lead);
        }
    }
}
