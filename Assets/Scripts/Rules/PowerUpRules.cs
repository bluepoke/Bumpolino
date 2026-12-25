using System;

namespace Bumpolino.Rules
{
    /// <summary>Decides who gets which Power-Up and how long it lasts. Repeatable like the other race rules.</summary>
    public static class PowerUpRules
    {
        public const float SecondsOfTurbo = 2.5f;
        public const float SecondsOfShield = 6f;
        public const float SecondsOfSlipping = 1.2f;

        /// <summary>How long an oil slick lies on the Track.</summary>
        public const float SecondsOfOilSlick = 15f;

        /// <summary>How long it takes until there is a crate again where one was taken.</summary>
        const float SecondsUntilCrateIsBack = 6f;

        const int Kinds = 3;

        /// <param name="chance">A random number from 0 to 1.</param>
        public static PowerUp Draw(float chance) => (PowerUp)(1 + Math.Min(Kinds - 1, (int)(chance * Kinds)));

        /// <summary>Whether the Vehicle can take a crate.</summary>
        public static bool HasRoom(PowerUpState state) => state.Carried == PowerUp.None;

        /// <summary>Gives a Power-Up to a Vehicle that has room for it.</summary>
        public static PowerUpState Collect(PowerUpState state, PowerUp found)
        {
            if (HasRoom(state)) state.Carried = found;
            return state;
        }

        /// <param name="isButtonDown">Whether the Player holds the button for the Power-Up.</param>
        /// <param name="canUse">Whether the Driver is there and may drive.</param>
        /// <param name="seconds">How long the step takes.</param>
        /// <returns>Also the Power-Up that was used in this step, if any.</returns>
        public static (PowerUpState state, PowerUp used) Step(PowerUpState state, bool isButtonDown, bool canUse, float seconds)
        {
            state.SecondsLeftOfTurbo = Math.Max(0f, state.SecondsLeftOfTurbo - seconds);
            state.SecondsLeftOfShield = Math.Max(0f, state.SecondsLeftOfShield - seconds);
            state.SecondsLeftOfSlipping = Math.Max(0f, state.SecondsLeftOfSlipping - seconds);

            // The turbo needs somebody who drives.
            if (!canUse) state.SecondsLeftOfTurbo = 0f;

            var used = isButtonDown && !state.IsButtonDown && canUse ? state.Carried : PowerUp.None;
            state.IsButtonDown = isButtonDown;
            if (used == PowerUp.None) return (state, used);

            state.Carried = PowerUp.None;
            if (used == PowerUp.Turbo) state.SecondsLeftOfTurbo = SecondsOfTurbo;
            if (used == PowerUp.Shield)
            {
                state.SecondsLeftOfShield = SecondsOfShield;
                state.SecondsLeftOfSlipping = 0f;
            }
            return (state, used);
        }

        /// <summary>The Vehicle has driven into an oil slick.</summary>
        public static PowerUpState Slip(PowerUpState state)
        {
            if (!state.IsShielded) state.SecondsLeftOfSlipping = SecondsOfSlipping;
            return state;
        }

        /// <summary>Whoever is placed on the Track again stands still at first. What is carried stays.</summary>
        public static PowerUpState AfterReset(PowerUpState state)
        {
            state.SecondsLeftOfTurbo = state.SecondsLeftOfSlipping = 0f;
            return state;
        }

        /// <param name="secondsUntilBack">0 as long as the crate is there.</param>
        /// <param name="isTaken">Whether a Vehicle takes it in this step.</param>
        /// <param name="seconds">How long the step takes.</param>
        public static float StepCrate(float secondsUntilBack, bool isTaken, float seconds) =>
            isTaken ? SecondsUntilCrateIsBack : Math.Max(0f, secondsUntilBack - seconds);
    }
}
