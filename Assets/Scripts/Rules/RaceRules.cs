namespace Bumpolino.Rules
{
    /// <summary>Decides what counts in a Race. The same state and facts always lead to the same result.</summary>
    public static class RaceRules
    {
        public static (RaceProgress progress, RaceEvents events) Step(RaceConfiguration configuration, RaceProgress progress, StepFacts facts)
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

            // Which Checkpoint is next, or was passed that many before it.
            int Counted(int back)
            {
                var place = (progress.CheckpointsPassed - back) % configuration.Checkpoints;
                return place < 0 ? place + configuration.Checkpoints : place;
            }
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
