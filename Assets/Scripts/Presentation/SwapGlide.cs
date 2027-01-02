using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a camera glide to the other place of a Vehicle after a Swap, instead of jumping there with it.</summary>
    sealed class SwapGlide
    {
        const float Seconds = 0.6f;

        readonly Vehicle vehicle;
        readonly PowerUps powerUps;
        int swaps;
        float secondsLeft;

        // To where it was before.
        Vector3 back;

        // The place that was followed in the last frame.
        Vector3 followed;

        public SwapGlide(Vehicle vehicle)
        {
            this.vehicle = vehicle;
            powerUps = vehicle.GetComponent<PowerUps>();
            swaps = powerUps.State.Swaps;
        }

        /// <summary>Whether it is still on the way.</summary>
        public bool IsUnderway => secondsLeft > 0f;

        /// <summary>1 where it was before, 0 once it is there.</summary>
        public float ShareLeft => Mathf.SmoothStep(0f, 1f, secondsLeft / Seconds);

        /// <summary>Moves on by one frame.</summary>
        /// <returns>Whether the Vehicle has changed places since the last one.</returns>
        public bool Step(float deltaTime, out Vector3 place)
        {
            place = vehicle.transform.position;
            var hasSwapped = powerUps.State.Swaps != swaps;
            if (hasSwapped) (swaps, back, secondsLeft) = (powerUps.State.Swaps, followed - place, Seconds);
            else secondsLeft = Mathf.Max(0f, secondsLeft - deltaTime);
            place = followed = place + back * ShareLeft;
            return hasSwapped;
        }
    }
}
