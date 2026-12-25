using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>A Race over three laps on a Track with six Checkpoints, 0 being the start and finish line.</summary>
    public abstract class RaceRuleTests
    {
        protected const float Second = 1f;

        protected static readonly RaceConfiguration ThreeLaps = new RaceConfiguration(laps: 3, checkpoints: 6);

        protected static readonly RaceClock Underway = new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = 60f };

        protected RaceProgress progress;
        protected RaceEvents events;

        [SetUp]
        public void LineUp() => progress = default;

        protected void DriveLaps(int laps)
        {
            for (var lap = 0; lap < laps; lap++) Pass(0, 1, 2, 3, 4, 5);
        }

        protected void Pass(params int[] checkpoints)
        {
            foreach (var checkpoint in checkpoints) Step(Facts(checkpoint));
        }

        protected void PassBackwards(params int[] checkpoints)
        {
            foreach (var checkpoint in checkpoints) Step(Facts(checkpoint, backwards: true));
        }

        protected void Step(StepFacts facts, float seconds = Second) =>
            (progress, events) = RaceRules.Step(ThreeLaps, Underway, progress, facts, seconds);

        protected static StepFacts Facts(int checkpoint, bool backwards = false) =>
            new StepFacts { PassedCheckpoint = checkpoint, Backwards = backwards };
    }
}
