namespace Bumpolino.Rules
{
    /// <summary>How far a Cup has got.</summary>
    public readonly struct CupStage
    {
        /// <summary>The number of the Race, from 1.</summary>
        public readonly int Race;

        /// <summary>How many there are.</summary>
        public readonly int Races;

        public CupStage(int race, int races) => (Race, Races) = (race, races);

        public bool IsLastRace => Race == Races;
    }
}
