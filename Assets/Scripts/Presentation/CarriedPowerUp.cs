using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Notices when a Vehicle takes a Power-Up out of a crate and when it uses it.</summary>
    sealed class CarriedPowerUp
    {
        // Longer than it takes the Host to say that a Power-Up was not used after all.
        const float SecondsToTakeBack = 1f;

        PowerUp carried;
        PowerUp lastUsed;
        float timeOfUse = float.NegativeInfinity;

        public CarriedPowerUp(PowerUp carried) => this.carried = carried;

        /// <param name="now">What the Vehicle carries in this frame.</param>
        /// <returns>What it has found and used since the last frame, usually nothing.</returns>
        public (PowerUp found, PowerUp used) Follow(PowerUp now)
        {
            var before = carried;
            carried = now;
            if (before != PowerUp.None && now == PowerUp.None)
            {
                lastUsed = before;
                timeOfUse = Time.time;
                return (PowerUp.None, before);
            }
            // Otherwise it was not used after all, as this PC had predicted.
            var isNew = now != lastUsed || Time.time - timeOfUse > SecondsToTakeBack;
            return (before == PowerUp.None && isNew ? now : PowerUp.None, PowerUp.None);
        }
    }
}
