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

        /// <summary>How long it takes until there is a crate again after one was taken.</summary>
        const float SecondsUntilCrateIsBack = 4f;

        public const float SecondsOfGiant = 6f;
        public const float SecondsToGrow = 0.4f;
        public const float SecondsOfSpring = 0.6f;
        public const float SecondsOfPunch = 0.6f;

        /// <summary>How many times as long, wide and high a giant car is.</summary>
        const float SizeOfGiant = 1.6f;

        /// <summary>By which share a good one is more frequent for the last one than for one in the middle, and less for the first one.</summary>
        const float AdvantageOfLast = 0.3f;

        static readonly (PowerUp kind, bool isGood)[] Kinds =
        {
            (PowerUp.Turbo, true), (PowerUp.GiantCar, true), (PowerUp.BoxingGlove, true),
            (PowerUp.OilSlick, false), (PowerUp.Shield, false), (PowerUp.JumpSpring, false)
        };

        /// <param name="chance">A random number from 0 to 1.</param>
        /// <param name="howFarBack">From 0 for the first one in the Race to 1 for the last one.</param>
        public static PowerUp Draw(float chance, float howFarBack)
        {
            var advantage = AdvantageOfLast * (2f * howFarBack - 1f);
            var left = chance * Kinds.Length;
            foreach (var (kind, isGood) in Kinds)
            {
                left -= isGood ? 1f + advantage : 1f - advantage;
                if (left < 0f) return kind;
            }
            return Kinds[Kinds.Length - 1].kind;
        }

        /// <summary>How many times as large as usual the Vehicle is. Grows and shrinks bit by bit.</summary>
        public static float SizeOf(PowerUpState state) => 1f + (SizeOfGiant - 1f) * ShareOfGiant(state);

        /// <returns>0 for the usual size and 1 for a giant car.</returns>
        public static float ShareOfGiant(PowerUpState state) =>
            Math.Clamp(Math.Min(state.SecondsLeftOfGiant, SecondsOfGiant - state.SecondsLeftOfGiant) / SecondsToGrow, 0f, 1f);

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
        /// <param name="isUseful">False if what is carried would have no effect now. Then it is kept.</param>
        /// <returns>Also the Power-Up that was used in this step, if any.</returns>
        public static (PowerUpState state, PowerUp used) Step(PowerUpState state, bool isButtonDown, bool canUse, float seconds, bool isUseful = true)
        {
            state.SecondsLeftOfTurbo = Math.Max(0f, state.SecondsLeftOfTurbo - seconds);
            state.SecondsLeftOfShield = Math.Max(0f, state.SecondsLeftOfShield - seconds);
            state.SecondsLeftOfSlipping = Math.Max(0f, state.SecondsLeftOfSlipping - seconds);

            state.SecondsLeftOfGiant = Math.Max(0f, state.SecondsLeftOfGiant - seconds);
            state.SecondsLeftOfSpring = Math.Max(0f, state.SecondsLeftOfSpring - seconds);
            state.SecondsLeftOfPunch = Math.Max(0f, state.SecondsLeftOfPunch - seconds);

            // They need somebody who drives. The giant car takes a moment to shrink.
            if (!canUse)
            {
                state.SecondsLeftOfTurbo = 0f;
                state.SecondsLeftOfGiant = Math.Min(state.SecondsLeftOfGiant, SecondsToGrow * ShareOfGiant(state));
            }

            var used = isButtonDown && !state.IsButtonDown && canUse && isUseful ? state.Carried : PowerUp.None;
            state.IsButtonDown = isButtonDown;
            if (used == PowerUp.None) return (state, used);

            state.Carried = PowerUp.None;
            if (used == PowerUp.Turbo) state.SecondsLeftOfTurbo = SecondsOfTurbo;
            if (used == PowerUp.Shield)
            {
                state.SecondsLeftOfShield = SecondsOfShield;
                state.SecondsLeftOfSlipping = 0f;
            }
            // One that is giant already goes on from the size it has.
            if (used == PowerUp.GiantCar) state.SecondsLeftOfGiant = SecondsOfGiant - SecondsToGrow * ShareOfGiant(state);
            if (used == PowerUp.JumpSpring) state.SecondsLeftOfSpring = SecondsOfSpring;
            if (used == PowerUp.BoxingGlove) state.SecondsLeftOfPunch = SecondsOfPunch;
            return (state, used);
        }

        /// <summary>The Vehicle has driven into an oil slick.</summary>
        public static PowerUpState Slip(PowerUpState state)
        {
            if (!state.IsShielded) state.SecondsLeftOfSlipping = SecondsOfSlipping;
            return state;
        }

        /// <summary>Whoever is placed on the Track again stands still at first and needs no more room than others. What is carried stays.</summary>
        public static PowerUpState AfterReset(PowerUpState state)
        {
            state.SecondsLeftOfTurbo = state.SecondsLeftOfSlipping = state.SecondsLeftOfGiant = 0f;
            state.SecondsLeftOfSpring = state.SecondsLeftOfPunch = 0f;
            return state;
        }

        /// <param name="secondsUntilBack">0 as long as the crate is there.</param>
        /// <param name="isTaken">Whether a Vehicle takes it in this step.</param>
        /// <param name="seconds">How long the step takes.</param>
        public static float StepCrate(float secondsUntilBack, bool isTaken, float seconds) =>
            isTaken ? SecondsUntilCrateIsBack : Math.Max(0f, secondsUntilBack - seconds);
    }
}
