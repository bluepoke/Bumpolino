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

        public float SecondsLeftOfMagnet;

        /// <summary>Until the bees are gone, including their flight to the Vehicle.</summary>
        public float SecondsLeftOfBees;

        /// <summary>The place in the world where the bees were sent off.</summary>
        public float BeesFromX, BeesFromY, BeesFromZ;

        /// <summary>For so long the scare horn is still out.</summary>
        public float SecondsLeftOfHorn;

        /// <summary>After the scare horn of another one.</summary>
        public float SecondsLeftOfScare;

        /// <summary>How many times the Vehicle has swapped places with another one, whichever of them wanted to. So everybody notices each time once.</summary>
        public int Swaps;

        /// <summary>For so long it is still shown.</summary>
        public float SecondsLeftOfSwap;

        /// <summary>The place in the world where it was before.</summary>
        public float SwapFromX, SwapFromY, SwapFromZ;

        public bool HasTurbo => SecondsLeftOfTurbo > 0f;
        public bool IsShielded => SecondsLeftOfShield > 0f;
        public bool IsSlipping => SecondsLeftOfSlipping > 0f;
        public bool HasMagnet => SecondsLeftOfMagnet > 0f;

        /// <summary>Whether bees are on their way to the Vehicle.</summary>
        public bool AreBeesComing => SecondsLeftOfBees > PowerUpRules.SecondsOfBees;

        /// <summary>Whether bees bother the Driver.</summary>
        public bool HasBees => SecondsLeftOfBees > 0f && !AreBeesComing;

        public bool IsScared => SecondsLeftOfScare > 0f;
    }
}
