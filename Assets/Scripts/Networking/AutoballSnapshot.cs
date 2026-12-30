using Bumpolino.Rules;
using Bumpolino.Simulation;

namespace Bumpolino.Networking
{
    /// <summary>What is the same for everybody in Autoball, on its way from the Host.</summary>
    public struct AutoballSnapshot
    {
        public int Stage;
        public float SecondsInStage;
        public float SecondsPlayed;
        public int GoalsOfStripes;
        public int GoalsOfDots;

        public static AutoballSnapshot Of(Autoball autoball) => new AutoballSnapshot
        {
            Stage = (int)autoball.Game.Stage,
            SecondsInStage = autoball.Game.SecondsInStage,
            SecondsPlayed = autoball.Game.SecondsPlayed,
            GoalsOfStripes = autoball.Game.GoalsOfStripes,
            GoalsOfDots = autoball.Game.GoalsOfDots
        };

        public void HandTo(Autoball autoball) => autoball.Accept(new AutoballGame
        {
            Stage = (AutoballStage)Stage,
            SecondsInStage = SecondsInStage,
            SecondsPlayed = SecondsPlayed,
            GoalsOfStripes = GoalsOfStripes,
            GoalsOfDots = GoalsOfDots
        });
    }
}
