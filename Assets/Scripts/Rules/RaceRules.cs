using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Decides what counts in a Race. The same state and facts always lead to the same result.</summary>
    public static class RaceRules
    {
        const float SecondsUntilReset = 2f;

        // Pressing on the rhythm of the lights should do, as well as a quick reaction to the green one.
        const float EarliestForStartBoost = 0.2f;
        const float LatestForStartBoost = 0.35f;
        const float SecondsOfStartBoost = 1.2f;

        /// <summary>m/s. Less than half of what a Vehicle can do.</summary>
        const float FastestToRefuel = 11f;

        /// <summary>For an empty tank.</summary>
        const float SecondsToRefuel = 4f;

        /// <param name="seconds">How long the step lasted.</param>
        public static (RaceProgress progress, RaceEvents events) Step(RaceConfiguration configuration, RaceClock clock, RaceProgress progress, StepFacts facts, float seconds)
        {
            if (progress.IsOut) return (progress, RaceEvents.None);
            var isOver = clock.Phase == RacePhase.Over;
            var (moved, events) = isOver ? (progress, RaceEvents.None) : StepLaps(configuration, progress, facts);
            events |= StepStartBoost(clock, ref moved, facts, seconds);
            if (configuration.HasRefuelling && clock.IsRunning && !moved.HasFinished) StepFuel(configuration, ref moved, facts, seconds);
            if (facts.Mobility == Mobility.Free) moved.SecondsHelpless = 0f;
            if (facts.Mobility == Mobility.Helpless) moved.SecondsHelpless += seconds;
            if (moved.SecondsHelpless < SecondsUntilReset) return (moved, events);

            moved.SecondsHelpless = 0f;
            // The last Checkpoint lies before the missed part.
            moved.HasMissedCheckpoint = false;
            return (moved, events | RaceEvents.Reset);
        }

        /// <summary>Leads through the Race from the first Vehicle that enters to its end.</summary>
        public static RaceClock StepClock(RaceClock clock, RaceFacts facts, float seconds)
        {
            var everybodyHasFinished = facts.Finished >= facts.Vehicles;
            switch (clock.Phase)
            {
                case RacePhase.Gathering when facts.Vehicles == 0: return clock;
                case RacePhase.Gathering when facts.SomebodyEntered: return default;
                case RacePhase.Gathering when clock.SecondsInPhase >= RaceClock.SecondsToGetReady: return Begin(RacePhase.Lights);
                case RacePhase.Lights when clock.SecondsInPhase >= RaceClock.SecondsOfLights: return Begin(RacePhase.Underway);
                case RacePhase.Underway when facts.Finished > 0: return Begin(everybodyHasFinished ? RacePhase.Over : RacePhase.LastChance);
                case RacePhase.LastChance when everybodyHasFinished || clock.SecondsInPhase >= RaceClock.SecondsToFinish: return Begin(RacePhase.Over);
            }
            clock.SecondsInPhase += seconds;
            return clock;

            static RaceClock Begin(RacePhase phase) => new RaceClock { Phase = phase };
        }

        /// <summary>Which Vehicle is first, second and so on. Counts through the given ones from 0.</summary>
        /// <remarks>Whoever is out of a Knockout is behind all who are still in, and the first who went out is the last one.</remarks>
        /// <param name="vehicles">How far each has got, and how many metres of road it has covered since its last Checkpoint.</param>
        public static IReadOnlyList<int> Order(IReadOnlyList<(RaceProgress progress, float metresPastCheckpoint)> vehicles) =>
            Enumerable.Range(0, vehicles.Count)
                .OrderBy(i => vehicles[i].progress.OutAtPosition)
                .ThenBy(i => vehicles[i].progress.HasFinished ? vehicles[i].progress.FinishPosition : int.MaxValue)
                .ThenByDescending(i => vehicles[i].progress.CheckpointsPassed - vehicles[i].progress.CheckpointsGoneBack)
                .ThenByDescending(i => vehicles[i].metresPastCheckpoint)
                .ToArray();

        /// <summary>Two Vehicles have swapped places, and with them how far they have got. What belongs to them stays theirs, such as their fuel.</summary>
        public static (RaceProgress one, RaceProgress other) SwapPlaces(RaceProgress one, RaceProgress other) =>
            (AtPlaceOf(one, other), AtPlaceOf(other, one));

        static RaceProgress AtPlaceOf(RaceProgress progress, RaceProgress other)
        {
            progress.CheckpointsPassed = other.CheckpointsPassed;
            progress.CheckpointsGoneBack = other.CheckpointsGoneBack;
            progress.HasMissedCheckpoint = other.HasMissedCheckpoint;
            // Has not tried yet to get away from there.
            progress.SecondsHelpless = 0f;
            return progress;
        }

        static RaceEvents StepStartBoost(RaceClock clock, ref RaceProgress progress, StepFacts facts, float seconds)
        {
            if (clock.IsRunning) progress.SecondsLeftOfStartBoost = Math.Max(0f, progress.SecondsLeftOfStartBoost - seconds);
            if (progress.HasTriedStartBoost || !facts.Accelerates || clock.Phase == RacePhase.Gathering) return RaceEvents.None;

            progress.HasTriedStartBoost = true;
            var isRightMoment = clock.SecondsAroundGreen <= (clock.IsRunning ? LatestForStartBoost : EarliestForStartBoost);
            if (!isRightMoment) return RaceEvents.None;
            progress.SecondsLeftOfStartBoost = SecondsOfStartBoost;
            return RaceEvents.StartBoost;
        }

        static void StepFuel(RaceConfiguration configuration, ref RaceProgress progress, StepFacts facts, float seconds)
        {
            var refuels = facts.IsInRefuellingBay && facts.MetresDriven <= FastestToRefuel * seconds;
            progress.FuelUsed = refuels
                ? Math.Max(0f, progress.FuelUsed - seconds / SecondsToRefuel)
                : Math.Min(1f, progress.FuelUsed + facts.MetresDriven / configuration.MetresPerTank);
        }

        static (RaceProgress, RaceEvents) StepLaps(RaceConfiguration configuration, RaceProgress progress, StepFacts facts)
        {
            if (progress.HasFinished || !(facts.PassedCheckpoint is { } passed)) return (progress, RaceEvents.None);

            var isNext = passed == progress.NextCheckpoint(configuration);
            var isDue = passed == progress.DueCheckpoint(configuration);
            if (facts.Backwards)
            {
                if (progress.HasMissedCheckpoint && (isNext || isDue))
                {
                    var (back, events) = PassUpTo(isDue, configuration, progress, facts);
                    // It lies ahead again, so that coming through it once more on the way on is no shortcut.
                    back.CheckpointsGoneBack = 1;
                    return (back, events);
                }
                // One may be left out on the way back too.
                for (var further = 1; further <= 2; further++)
                    if (passed == progress.NextCheckpoint(configuration, progress.CheckpointsGoneBack + further))
                    {
                        progress.CheckpointsGoneBack += further;
                        break;
                    }
                return (progress, RaceEvents.None);
            }
            if (isNext) return PassUpTo(false, configuration, progress, facts);
            for (var ago = progress.CheckpointsGoneBack; ago > 0 && ago > progress.CheckpointsGoneBack - 2; ago--)
                if (passed == progress.NextCheckpoint(configuration, ago))
                {
                    progress.CheckpointsGoneBack = ago - 1;
                    return (progress, RaceEvents.None);
                }
            if (isDue) return PassUpTo(true, configuration, progress, facts);
            if (progress.HasMissedCheckpoint) return (progress, RaceEvents.None);
            progress.HasMissedCheckpoint = true;
            return (progress, RaceEvents.CheckpointMissed);
        }

        /// <param name="isDue">Whether the next one has been left out and the one after it has been passed.</param>
        static (RaceProgress, RaceEvents) PassUpTo(bool isDue, RaceConfiguration configuration, RaceProgress progress, StepFacts facts)
        {
            var (moved, events) = PassNext(configuration, progress, facts);
            if (!isDue || moved.HasFinished) return (moved, events);
            var (due, more) = PassNext(configuration, moved, facts);
            return (due, events | more);
        }

        static (RaceProgress, RaceEvents) PassNext(RaceConfiguration configuration, RaceProgress progress, StepFacts facts)
        {
            var events = progress.HasMissedCheckpoint ? RaceEvents.BackOnTrack : RaceEvents.None;
            var isLine = progress.CheckpointsPassed % configuration.Checkpoints == 0;
            progress.HasMissedCheckpoint = false;
            progress.CheckpointsGoneBack = 0;
            progress.CheckpointsPassed++;
            if (!isLine || progress.CheckpointsPassed == 1) return (progress, events);

            if (progress.CheckpointsPassed > configuration.Laps * configuration.Checkpoints) progress.FinishPosition = facts.AlreadyFinished + 1;
            return (progress, events | (progress.HasFinished ? RaceEvents.Finished : RaceEvents.LapStarted));
        }
    }
}
