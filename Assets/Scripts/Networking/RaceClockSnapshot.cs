using Bumpolino.Rules;
using Bumpolino.Simulation;

namespace Bumpolino.Networking
{
    /// <summary>What is the same for all Vehicles in a Race or a Derby, on its way from the Host.</summary>
    public struct RaceClockSnapshot
    {
        public int Phase;
        public float SecondsInPhase;
        public float SecondsSinceGreen;

        public static RaceClockSnapshot Of(Contest race) => new RaceClockSnapshot
        {
            Phase = (int)race.Clock.Phase,
            SecondsInPhase = race.Clock.SecondsInPhase,
            SecondsSinceGreen = (float)race.SecondsSinceGreen
        };

        /// <param name="deltaTime">How long the step lasts by which the Race goes on.</param>
        public void HandTo(Contest race, float deltaTime) =>
            race.Accept(new RaceClock { Phase = (RacePhase)Phase, SecondsInPhase = SecondsInPhase }, SecondsSinceGreen, deltaTime);
    }
}
