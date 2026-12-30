namespace Bumpolino.Rules
{
    /// <summary>What is the same for everybody in Autoball. Small enough to be copied and compared every step.</summary>
    public struct AutoballGame
    {
        public AutoballStage Stage;

        /// <summary>Since the current stage began.</summary>
        public float SecondsInStage;

        /// <summary>Since the green light, without those between a Goal and the next kick-off.</summary>
        public float SecondsPlayed;

        public int GoalsOfStripes;
        public int GoalsOfDots;

        public int GoalsOf(Team team) => team == Team.Stripes ? GoalsOfStripes : GoalsOfDots;

        /// <summary>The Team with more Goals. Null in a tie.</summary>
        public Team? Leading => GoalsOfStripes == GoalsOfDots ? null : GoalsOfStripes > GoalsOfDots ? Team.Stripes : Team.Dots;
    }
}
