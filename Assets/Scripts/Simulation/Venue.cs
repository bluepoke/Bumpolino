using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Where Vehicles compete: a Track or an Arena. Says what everybody has to know who does not care which of them it is.</summary>
    public abstract class Venue : MonoBehaviour
    {
        // m above or below a Puddle that still count as in it.
        const float DepthOfPuddles = 1f;

        [SerializeField, Range(0.3f, 1f), Tooltip("Share of their grip that Vehicles have here. 1 on asphalt")] float grip = 1f;
        [SerializeField, Range(0.3f, 1f), Tooltip("The same in the rain")] float gripInRain = 0.7f;
        [SerializeField] Puddle[] puddles = { };
        [SerializeField, Tooltip("There are these too when it rains")] Puddle[] puddlesInRain = { };

        Weather weather;
        Puddle[] puddlesNow;

        /// <summary>What it is driven in. To be settled before Vehicles drive.</summary>
        public Weather Weather
        {
            get => weather;
            set
            {
                if (weather == value) return;
                weather = value;
                puddlesNow = null;
                WeatherChanged?.Invoke();
            }
        }

        public event Action WeatherChanged;

        /// <summary>Share of their grip that Vehicles have here in this Weather.</summary>
        public float Grip => weather == Weather.Rain ? gripInRain : grip;

        /// <summary>More of them in the rain.</summary>
        public IReadOnlyList<Puddle> Puddles => PuddlesNow;

        Puddle[] PuddlesNow => puddlesNow ??= weather == Weather.Rain ? puddles.Concat(puddlesInRain).ToArray() : puddles;

        /// <summary>The middle of a Puddle on the ground, looking along its length.</summary>
        public abstract Pose MiddleOf(Puddle puddle);

        /// <summary>A place on the ground at the edge of a Puddle or between that and its middle.</summary>
        /// <param name="angle">In radians, 0 is to the right.</param>
        /// <param name="share">0 in the middle, 1 at the edge.</param>
        public abstract Vector3 PointIn(Puddle puddle, float angle, float share);

        /// <summary>Whether a place on the ground is in a Puddle.</summary>
        public bool IsInPuddle(Vector3 place)
        {
            foreach (var puddle in PuddlesNow)
            {
                var middle = MiddleOf(puddle);
                var offset = Quaternion.Inverse(middle.rotation) * (place - middle.position);
                if (Mathf.Abs(offset.y) < DepthOfPuddles && puddle.Has(new Vector2(offset.x, offset.z))) return true;
            }
            return false;
        }

        /// <summary>Whether a place on the ground is in a Puddle, in the River or in the Sea.</summary>
        public bool IsWet(Vector3 place) => place.y < WaterLevelAt(place) || IsInPuddle(place);

        /// <summary>How high the water reaches at a place, in the River or the Sea. Below everything where there is none.</summary>
        public virtual float WaterLevelAt(Vector3 place) => float.MinValue;

        /// <summary>Whether the ground is rough there.</summary>
        internal virtual bool IsRoughAt(Vector3 place) => false;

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
