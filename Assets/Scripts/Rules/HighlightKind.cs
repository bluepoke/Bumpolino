namespace Bumpolino.Rules
{
    /// <summary>What can be worth showing again. What is worth more comes later.</summary>
    public enum HighlightKind
    {
        Crash = 0,

        /// <summary>Throws the Driver out of a Knockout.</summary>
        EjectorSeat = 1,

        /// <summary>In Autoball.</summary>
        Goal = 2
    }
}
