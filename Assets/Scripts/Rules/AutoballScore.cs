namespace Bumpolino.Rules
{
    /// <summary>For which Team a Vehicle plays Autoball and what it has achieved. Small enough to be copied and compared every step.</summary>
    public struct AutoballScore
    {
        public Team Team;

        public int Goals;

        public int OwnGoals;
    }
}
