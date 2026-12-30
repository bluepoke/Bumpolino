using System;

namespace Bumpolino.Rules
{
    /// <summary>Decides which impacts are Bumps and who was Bumped. Repeatable like the other race rules.</summary>
    public static class BumpRules
    {
        /// <summary>m/s. Anything weaker is just a light touch.</summary>
        public const float WeakestBump = 4f;

        /// <summary>Only who caused less than this share of the impact counts as the one who was Bumped.</summary>
        const float LargestOwnShare = 0.6f;

        /// <summary>Further impacts within it still belong to the same Bump.</summary>
        internal const float SecondsPerBump = 1f;

        /// <summary>Whether the Vehicle itself drove into the other one, which then has caused nothing.</summary>
        public static bool HasRammed(Impact impact) => impact.OwnSpeed > impact.Strength * LargestOwnShare;

        /// <param name="impact">What the Vehicle was hit by in this step, if anything.</param>
        /// <param name="seconds">How long the step takes.</param>
        public static BumpState Step(BumpState state, Impact? impact, float seconds)
        {
            state.SecondsLeftOfBump = Math.Max(0f, state.SecondsLeftOfBump - seconds);
            if (!(impact is { } hit) || hit.Strength < WeakestBump || HasRammed(hit)) return state;

            if (state.SecondsLeftOfBump == 0f)
            {
                state.BumpsTaken++;
                state.SecondsLeftOfBump = SecondsPerBump;
            }
            return state;
        }
    }
}
