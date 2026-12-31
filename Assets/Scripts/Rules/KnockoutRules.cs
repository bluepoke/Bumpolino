using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Decides who is out of a Knockout. Everything else is as in a Race. Repeatable like the other race rules.</summary>
    public static class KnockoutRules
    {
        /// <summary>With fewer of them nobody could be out.</summary>
        public const int FewestVehicles = 2;

        /// <summary>One is out after each, until one is left. Never none, because the Vehicles enter one after the other.</summary>
        public static int LapsFor(int vehicles) => Math.Max(1, vehicles - 1);

        /// <summary>
        /// Throws out the last one as soon as all others who are still in have finished the lap, and the next one too if that
        /// is already true for the lap after it. To be called after each Vehicle that has moved on, so that those who finish a lap
        /// in the same step are told apart.
        /// </summary>
        /// <param name="vehicles">How far each has got, and how many metres of road it has covered since its last Checkpoint.</param>
        /// <param name="secondsSinceGreen">When that is.</param>
        /// <returns>How far each has got now, in the same order.</returns>
        public static IReadOnlyList<RaceProgress> ThrowOutLast(IReadOnlyList<(RaceProgress progress, float metresPastCheckpoint)> vehicles, RaceConfiguration configuration, float secondsSinceGreen)
        {
            var now = vehicles.ToArray();
            while (WhoIsOut(now, configuration) is { } loser) now[loser].progress = ThrowOut(now[loser].progress, now.Count(vehicle => !vehicle.progress.IsOut), secondsSinceGreen);
            return now.Select(vehicle => vehicle.progress).ToArray();
        }

        /// <summary>Throws out everybody who is still in but the first one, because the last chance is over. The order stays.</summary>
        /// <param name="vehicles">How far each has got, and how many metres of road it has covered since its last Checkpoint.</param>
        /// <param name="secondsSinceGreen">When that is.</param>
        /// <returns>How far each has got now, in the same order.</returns>
        public static IReadOnlyList<RaceProgress> ThrowOutAllButFirst(IReadOnlyList<(RaceProgress progress, float metresPastCheckpoint)> vehicles, float secondsSinceGreen)
        {
            var now = vehicles.Select(vehicle => vehicle.progress).ToArray();
            var stillIn = RaceRules.Order(vehicles).Where(i => !now[i].IsOut).ToArray();
            for (var position = 2; position <= stillIn.Length; position++) now[stillIn[position - 1]] = ThrowOut(now[stillIn[position - 1]], position, secondsSinceGreen);
            return now;
        }

        /// <summary>The last one at the moment, from the middle of the lap on. Whoever is first of all has to be there.</summary>
        /// <param name="standings">How far each has got, from the first to the last.</param>
        /// <returns>Which of them it is, counted from 0. Null before the middle, and if nobody can go out any more.</returns>
        public static int? LastOne(IReadOnlyList<RaceProgress> standings, RaceConfiguration configuration)
        {
            var stillIn = standings.Count(progress => !progress.IsOut);
            if (stillIn < 2) return null;
            var middle = (LapOfGoingOut(standings.Count, stillIn) - 1) * configuration.Checkpoints + 1 + configuration.Checkpoints / 2;
            return standings.Any(progress => !progress.IsOut && progress.CheckpointsPassed >= middle) ? stillIn - 1 : (int?)null;
        }

        /// <summary>The lap after which somebody is out.</summary>
        /// <param name="vehicles">How many there were in the beginning.</param>
        /// <param name="position">The one of whoever is out. For the next one, how many are still in.</param>
        public static int LapOfGoingOut(int vehicles, int position) => vehicles - position + 1;

        static int? WhoIsOut(IReadOnlyList<(RaceProgress progress, float metresPastCheckpoint)> vehicles, RaceConfiguration configuration)
        {
            // Those who are out are at the end.
            var stillIn = RaceRules.Order(vehicles).Where(i => !vehicles[i].progress.IsOut).ToArray();
            if (stillIn.Length < 2) return null;
            var checkpoints = LapOfGoingOut(vehicles.Count, stillIn.Length) * configuration.Checkpoints + 1;
            var late = stillIn.Where(i => vehicles[i].progress.CheckpointsPassed < checkpoints).ToArray();
            return late.Length switch
            {
                0 => stillIn[stillIn.Length - 1],
                1 => late[0],
                _ => null
            };
        }

        static RaceProgress ThrowOut(RaceProgress progress, int position, float secondsSinceGreen)
        {
            progress.OutAtPosition = position;
            progress.WentOutAt = secondsSinceGreen;
            // Nobody has to go back or gets any faster now.
            progress.HasMissedCheckpoint = false;
            progress.SecondsLeftOfStartBoost = progress.SecondsHelpless = 0f;
            return progress;
        }
    }
}
