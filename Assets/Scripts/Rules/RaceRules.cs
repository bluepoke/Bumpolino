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

        /// <param name="seconds">How long the step lasted.</param>
        public static (RaceProgress progress, RaceEvents events) Step(RaceConfiguration configuration, RaceClock clock, RaceProgress progress, StepFacts facts, float seconds)
        {
            if (clock.Phase == RacePhase.Over) return (progress, RaceEvents.None);

            var (moved, events) = StepLaps(configuration, progress, facts);
            events |= StepStartBoost(clock, ref moved, facts, seconds);
            if (facts.Mobility == Mobility.Free) moved.SecondsHelpless = 0f;
            if (facts.Mobility == Mobility.Helpless) moved.SecondsHelpless += seconds;
            if (moved.SecondsHelpless < SecondsUntilReset) return (moved, events);

            moved.SecondsHelpless = 0f;
            // The last Checkpoint lies before the missed part.
            moved.HasMissedCheckpoint = false;
            return (moved, events | RaceEvents.Reset);
        }

        /// <summary>Leads through the Race from the first Player who joins to its end.</summary>
        public static RaceClock StepClock(RaceClock clock, RaceFacts facts, float seconds)
        {
            var everybodyHasFinished = facts.Finished >= facts.Vehicles;
            switch (clock.Phase)
            {
                case RacePhase.Gathering when facts.Vehicles == 0: return clock;
                case RacePhase.Gathering when facts.SomebodyJoined: return default;
                case RacePhase.Gathering when clock.SecondsInPhase >= RaceClock.SecondsToJoin: return Begin(RacePhase.Lights);
                case RacePhase.Lights when clock.SecondsInPhase >= RaceClock.Lights: return Begin(RacePhase.Underway);
                case RacePhase.Underway when facts.Finished > 0: return Begin(everybodyHasFinished ? RacePhase.Over : RacePhase.LastChance);
                case RacePhase.LastChance when everybodyHasFinished || clock.SecondsInPhase >= RaceClock.SecondsToFinish: return Begin(RacePhase.Over);
            }
            clock.SecondsInPhase += seconds;
            return clock;

            static RaceClock Begin(RacePhase phase) => new RaceClock { Phase = phase };
        }

        /// <summary>Which Vehicle is first, second and so on. Counts through the given ones from 0.</summary>
        /// <param name="vehicles">How far each has got, and how many metres of road it has covered since its last Checkpoint.</param>
        public static IReadOnlyList<int> Order(IReadOnlyList<(RaceProgress progress, float metresPastCheckpoint)> vehicles) =>
            Enumerable.Range(0, vehicles.Count)
                .OrderBy(i => vehicles[i].progress.HasFinished ? vehicles[i].progress.FinishPosition : int.MaxValue)
                .ThenByDescending(i => vehicles[i].progress.CheckpointsPassed - vehicles[i].progress.CheckpointsGoneBack)
                // Whoever has missed a Checkpoint has to go back there.
                .ThenByDescending(i => vehicles[i].progress.HasMissedCheckpoint ? 0f : vehicles[i].metresPastCheckpoint)
                .ToArray();

        static RaceEvents StepStartBoost(RaceClock clock, ref RaceProgress progress, StepFacts facts, float seconds)
        {
            if (clock.IsRunning) progress.SecondsOfStartBoost = Math.Max(0f, progress.SecondsOfStartBoost - seconds);
            if (progress.HasTriedStartBoost || !facts.Accelerates || clock.Phase == RacePhase.Gathering) return RaceEvents.None;

            progress.HasTriedStartBoost = true;
            var isRightMoment = clock.SecondsAroundGreen <= (clock.IsRunning ? LatestForStartBoost : EarliestForStartBoost);
            if (!isRightMoment) return RaceEvents.None;
            progress.SecondsOfStartBoost = SecondsOfStartBoost;
            return RaceEvents.StartBoost;
        }

        static (RaceProgress, RaceEvents) StepLaps(RaceConfiguration configuration, RaceProgress progress, StepFacts facts)
        {
            if (progress.HasFinished || !(facts.PassedCheckpoint is { } passed)) return (progress, RaceEvents.None);

            if (facts.Backwards)
            {
                if (passed == progress.LastCheckpoint(configuration)) progress.CheckpointsGoneBack++;
                return (progress, RaceEvents.None);
            }
            if (passed == progress.NextCheckpoint(configuration)) return PassNext(configuration, progress, facts);
            if (progress.CheckpointsGoneBack > 0 && passed == progress.NextCheckpoint(configuration, progress.CheckpointsGoneBack))
            {
                progress.CheckpointsGoneBack--;
                return (progress, RaceEvents.None);
            }
            if (progress.HasMissedCheckpoint) return (progress, RaceEvents.None);
            progress.HasMissedCheckpoint = true;
            return (progress, RaceEvents.CheckpointMissed);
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
