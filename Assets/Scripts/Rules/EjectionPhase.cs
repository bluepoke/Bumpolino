namespace Bumpolino.Rules
{
    /// <summary>What the Driver is doing after a Crash.</summary>
    public enum EjectionPhase
    {
        /// <summary>Drives as usual.</summary>
        Seated,

        /// <summary>Flies out through the windscreen and lands on the ground.</summary>
        Flying,

        /// <summary>Gets up and shakes their head.</summary>
        GettingUp,

        RunningBack,

        ClimbingIn,

        /// <summary>Drives again and can't be ejected for a while.</summary>
        Protected
    }
}
