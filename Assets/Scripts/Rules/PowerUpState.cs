namespace Bumpolino.Rules
{
    /// <summary>Which Power-Up a Vehicle carries and which ones have an effect on it.</summary>
    public struct PowerUpState
    {
        public PowerUp Carried;

        /// <summary>Whether the button was down in the last step. Only pressing it again uses the next Power-Up.</summary>
        public bool IsButtonDown;

        public float SecondsLeftOfTurbo;
        public float SecondsLeftOfShield;

        public float SecondsLeftOfGiant;

        /// <summary>For so long the spring is still stretched after a jump.</summary>
        public float SecondsLeftOfSpring;

        /// <summary>For so long the boxing glove is still out.</summary>
        public float SecondsLeftOfPunch;

        /// <summary>Where the boxing glove hit, in m to the right of the Vehicle and in front of it.</summary>
        public float PunchAside, PunchAhead;

        /// <summary>After an oil slick.</summary>
        public float SecondsLeftOfSlipping;

        public bool HasTurbo => SecondsLeftOfTurbo > 0f;
        public bool IsShielded => SecondsLeftOfShield > 0f;
        public bool IsSlipping => SecondsLeftOfSlipping > 0f;
    }
}
