namespace Bumpolino.Rules
{
    /// <summary>The parts of a Race or a Derby, in this order.</summary>
    public enum RacePhase
    {
        /// <summary>Waits until all Players are there.</summary>
        Gathering,

        /// <summary>The red lights come on one after the other.</summary>
        Lights,

        /// <summary>Begins with the green light.</summary>
        Underway,

        /// <summary>The winner has finished, the others still may. Only in a Race.</summary>
        LastChance,

        Over
    }
}
