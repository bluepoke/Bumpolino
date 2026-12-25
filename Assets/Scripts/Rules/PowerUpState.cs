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

        /// <summary>After an oil slick.</summary>
        public float SecondsLeftOfSlipping;

        public bool HasTurbo => SecondsLeftOfTurbo > 0f;
        public bool IsShielded => SecondsLeftOfShield > 0f;
        public bool IsSlipping => SecondsLeftOfSlipping > 0f;
    }
}
