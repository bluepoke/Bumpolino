namespace Bumpolino.Rules
{
    /// <summary>Decides what counts in a Race. The same state and facts always lead to the same result.</summary>
    public static class RaceRules
    {
        const float SecondsUntilReset = 2f;

        /// <param name="seconds">How long the step lasted.</param>
        public static (RaceProgress progress, RaceEvents events) Step(RaceConfiguration configuration, RaceProgress progress, StepFacts facts, float seconds)
        {
            var (moved, events) = StepLaps(configuration, progress, facts);
            moved.SecondsHelpless = facts.IsHelpless ? moved.SecondsHelpless + seconds : 0f;
            if (moved.SecondsHelpless < SecondsUntilReset) return (moved, events);

            moved.SecondsHelpless = 0f;
            // The last Checkpoint lies before the missed part.
            moved.HasMissedCheckpoint = false;
            return (moved, events | RaceEvents.Reset);
        }

        static (RaceProgress, RaceEvents) StepLaps(RaceConfiguration configuration, RaceProgress progress, StepFacts facts)
        {
            if (progress.HasFinished || !(facts.PassedCheckpoint is { } passed)) return (progress, RaceEvents.None);

            if (facts.Backwards)
            {
                if (passed == Counted(progress.CheckpointsGoneBack + 1)) progress.CheckpointsGoneBack++;
                return (progress, RaceEvents.None);
            }
            if (passed == Counted(0)) return PassNext(configuration, progress);
            if (progress.CheckpointsGoneBack > 0 && passed == Counted(progress.CheckpointsGoneBack))
            {
                progress.CheckpointsGoneBack--;
                return (progress, RaceEvents.None);
            }
            if (progress.HasMissedCheckpoint) return (progress, RaceEvents.None);
            progress.HasMissedCheckpoint = true;
            return (progress, RaceEvents.CheckpointMissed);

            int Counted(int back) => progress.CheckpointBefore(configuration, back);
        }

        static (RaceProgress, RaceEvents) PassNext(RaceConfiguration configuration, RaceProgress progress)
        {
            var events = progress.HasMissedCheckpoint ? RaceEvents.BackOnTrack : RaceEvents.None;
            var isLine = progress.CheckpointsPassed % configuration.Checkpoints == 0;
            progress.HasMissedCheckpoint = false;
            progress.CheckpointsGoneBack = 0;
            progress.CheckpointsPassed++;
            if (!isLine || progress.CheckpointsPassed == 1) return (progress, events);

            progress.HasFinished = progress.CheckpointsPassed > configuration.Laps * configuration.Checkpoints;
            return (progress, events | (progress.HasFinished ? RaceEvents.Finished : RaceEvents.LapStarted));
        }
    }
}
