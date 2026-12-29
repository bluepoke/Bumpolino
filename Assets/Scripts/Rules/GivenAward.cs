namespace Bumpolino.Rules
{
    /// <summary>An Award and the number that a Player got it for.</summary>
    public readonly struct GivenAward
    {
        public readonly Award Award;

        /// <summary>How many or how long, in s, and in km/h for the most violent Crash.</summary>
        public readonly int Number;

        public GivenAward(Award award, int number) => (Award, Number) = (award, number);
    }
}
