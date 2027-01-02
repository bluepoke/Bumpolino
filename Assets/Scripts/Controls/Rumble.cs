using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Decides when and how hard the gamepad of one Player rumbles, and lets it fade out.</summary>
    public sealed class Rumble
    {
        /// <summary>m/s at which the Vehicle and something else come together. Anything weaker is not felt, such as a light Bump.</summary>
        public const float WeakestHit = 8f;

        // m/s. Of the hardest one that still feels different from others.
        const float HardestHit = 24f;

        // Shares of what the motors can do.
        const float StrengthOfWeakestHit = 0.15f;
        const float StrengthOfHardestHit = 0.4f;
        const float StrengthOfWeakestCrash = 0.6f;

        const float SecondsOfHit = 0.2f;
        const float SecondsOfCrash = 0.5f;

        readonly IRumbleMotors motors;
        float strength;
        float seconds;
        float secondsLeft;

        public Rumble(IRumbleMotors motors) => this.motors = motors;

        /// <summary>What is left of it by now.</summary>
        float StrengthNow => secondsLeft > 0f ? strength * secondsLeft / seconds : 0f;

        /// <param name="jolt">m/s by which the Crash changed the speed of the Vehicle whose Driver was ejected.</param>
        public void FeelCrash(float jolt) => Begin(Mathf.Lerp(StrengthOfWeakestCrash, 1f, EjectionRules.ViolenceOf(jolt)), SecondsOfCrash);

        /// <param name="speed">m/s at which they came together.</param>
        public void FeelHit(float speed)
        {
            if (speed >= WeakestHit) Begin(Mathf.Lerp(StrengthOfWeakestHit, StrengthOfHardestHit, Mathf.InverseLerp(WeakestHit, HardestHit, speed)), SecondsOfHit);
        }

        /// <summary>Lets time pass.</summary>
        public void Step(float deltaTime)
        {
            if (secondsLeft <= 0f) return;
            secondsLeft -= deltaTime;
            motors.Set(StrengthNow);
        }

        /// <summary>At once. Does nothing if it is still already.</summary>
        public void Stop()
        {
            if (secondsLeft <= 0f) return;
            secondsLeft = 0f;
            motors.Set(0f);
        }

        /// <summary>Not if more than that is left of the last one.</summary>
        void Begin(float newStrength, float newSeconds)
        {
            if (newStrength <= StrengthNow) return;
            (strength, seconds, secondsLeft) = (newStrength, newSeconds, newSeconds);
            motors.Set(newStrength);
        }
    }
}
