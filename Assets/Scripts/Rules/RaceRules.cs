namespace Bumpolino.Rules
{
    /// <summary>Decides what counts in a Race. The same state and facts always lead to the same result.</summary>
    public static class RaceRules
    {
        public static (RaceProgress progress, RaceEvents events) Step(RaceConfiguration race, RaceProgress progress, StepFacts facts)
        {
            if (progress.HasFinished || facts.Backwards || !(facts.PassedCheckpoint is { } passed)) return (progress, RaceEvents.None);

            var next = progress.CheckpointsPassed % race.Checkpoints;
            if (passed != next) return Miss(race, progress, (passed - next + race.Checkpoints) % race.Checkpoints);

            var events = progress.HasMissedCheckpoint ? RaceEvents.BackOnTrack : RaceEvents.None;
            progress.HasMissedCheckpoint = false;
            progress.CheckpointsPassed++;
            if (passed != 0 || progress.CheckpointsPassed == 1) return (progress, events);

            progress.HasFinished = progress.CheckpointsPassed > race.Laps * race.Checkpoints;
            return (progress, events | (progress.HasFinished ? RaceEvents.Finished : RaceEvents.LapStarted));
        }

        /// <param name="ahead">How many Checkpoints lie between the next one and the one that was passed.</param>
        static (RaceProgress, RaceEvents) Miss(RaceConfiguration race, RaceProgress progress, int ahead)
        {
            // More than half a lap ahead means that the Vehicle has turned around and passes an earlier one again.
            if (progress.HasMissedCheckpoint || ahead > race.Checkpoints / 2) return (progress, RaceEvents.None);
            progress.HasMissedCheckpoint = true;
            return (progress, RaceEvents.CheckpointMissed);
        }
    }
}
