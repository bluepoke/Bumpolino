using UnityEngine;
using UnityEngine.Serialization;

namespace Bumpolino.Simulation
{
    /// <summary>Tells Vehicles where the ground is rough, because the road does not cover it, where it is wet and how much grip it has.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TrackSurface : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("track")] Venue venue;

        /// <summary>For ground that is only made when the game runs.</summary>
        internal void Belong(Venue to) => venue = to;

        public bool IsRoughAt(Vector3 place) => venue.IsRoughAt(place);

        /// <summary>Share of their grip that Vehicles have here.</summary>
        public float Grip => venue.Grip;

        public bool IsWetAt(Vector3 place) => venue.IsWet(place);

        /// <summary>m of water above a place on the ground, in the River or the Sea. Not more than 0 on land.</summary>
        public float DepthAt(Vector3 place) => venue.WaterLevelAt(place) - place.y;
    }
}
