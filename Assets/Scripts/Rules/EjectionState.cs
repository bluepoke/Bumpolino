namespace Bumpolino.Rules
{
    /// <summary>How far an Ejection has got. Small enough to be copied and compared every step.</summary>
    public struct EjectionState
    {
        public EjectionPhase Phase;

        public float SecondsInPhase;

        public float SecondsSinceCrash;

        /// <summary>m/s by which the Crash changed the speed of the Vehicle.</summary>
        public float Jolt;

        /// <summary>Whether nobody drives the Vehicle at the moment.</summary>
        public bool IsDriverOut => Phase != EjectionPhase.Seated && Phase != EjectionPhase.Protected;
    }
}
