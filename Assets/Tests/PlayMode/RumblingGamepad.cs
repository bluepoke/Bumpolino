using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Bumpolino.Tests
{
    /// <summary>A virtual gamepad that remembers how it was told to rumble.</summary>
    sealed class RumblingGamepad : Gamepad
    {
        /// <summary>From 0 to 1, one after the other.</summary>
        public readonly List<float> Strengths = new List<float>();

        public bool IsRumbling => Strengths.Count > 0 && Strengths[Strengths.Count - 1] > 0f;

        public override void SetMotorSpeeds(float lowFrequency, float highFrequency) => Strengths.Add(UnityEngine.Mathf.Max(lowFrequency, highFrequency));
    }
}
