namespace Bumpolino.Simulation
{
    /// <summary>What a Bot does for its Team in Autoball.</summary>
    enum AutoballRole
    {
        /// <summary>Goes for the Ball.</summary>
        Attack,

        /// <summary>Stays between the Ball and the own Goal.</summary>
        Guard,

        /// <summary>Waits for its turn where the Ball may get to, and collects Power-Ups.</summary>
        Support
    }
}
