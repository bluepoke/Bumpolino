using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets everything that warns of little fuel blink in step.</summary>
    static class FuelBlink
    {
        const float BlinksPerSecond = 1.5f;
        const float ShareLit = 0.6f;

        public static bool IsLit => Mathf.Repeat(Time.time * BlinksPerSecond, 1f) < ShareLit;
    }
}
