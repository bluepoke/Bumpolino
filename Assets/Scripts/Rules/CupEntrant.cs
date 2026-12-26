namespace Bumpolino.Rules
{
    /// <summary>A Player or a Bot in a Race of a Cup.</summary>
    public readonly struct CupEntrant
    {
        /// <summary>The same in every Race. Never shown.</summary>
        public readonly string Racer;

        /// <summary>From 0 at the front of the grid.</summary>
        public readonly int StartPlace;

        /// <summary>Those from the Races before.</summary>
        public readonly int Points;

        public CupEntrant(string racer, int startPlace, int points) => (Racer, StartPlace, Points) = (racer, startPlace, points);
    }
}
