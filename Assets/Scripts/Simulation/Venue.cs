using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Where Vehicles compete: a Track or an Arena. Says what everybody has to know who does not care which of them it is.</summary>
    public abstract class Venue : MonoBehaviour
    {
        /// <summary>What there is to know about the way that a Vehicle has covered in a step. Nothing where there is neither a road nor a Pit Lane.</summary>
        /// <param name="share">Of the way, after which it has passed a Checkpoint, or 1.</param>
        internal virtual StepFacts FactsOfMoving(Vector3 from, Vector3 to, out float share)
        {
            share = 1f;
            return default;
        }

        /// <summary>Whether the middle of a Vehicle is where nothing leads back from.</summary>
        public abstract bool IsLost(Vector3 place);

        /// <summary>A place on the ground where Vehicles drive. Null if it is not suited for a Power-Up Crate, so that it takes another attempt.</summary>
        /// <param name="roomToEdge">m</param>
        public abstract Pose? RandomPlace(float roomToEdge);

        /// <summary>Whether a Vehicle can go on where it comes down after a hop.</summary>
        /// <param name="forward">The way it flies.</param>
        public abstract bool CanLandAt(Vector3 place, Vector3 forward);

        /// <summary>Whether there is a Puddle on the ground below a place.</summary>
        public abstract bool IsPuddleBelow(Vector3 place);
    }
}
