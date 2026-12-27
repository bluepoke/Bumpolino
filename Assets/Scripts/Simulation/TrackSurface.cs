using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Tells Vehicles where the ground is rough, because the road does not cover it, where it is wet and how much grip it has.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TrackSurface : MonoBehaviour
    {
        [SerializeField] Track track;

        public bool IsRoughAt(Vector3 place) => track.IsBesideRoad(place);

        /// <summary>Share of their grip that Vehicles have here.</summary>
        public float Grip => track.Grip;

        public bool IsWetAt(Vector3 place) => track.IsWet(place);

        /// <summary>m of water above a place on the ground, in the River or the Sea. Not more than 0 on land.</summary>
        public float DepthAt(Vector3 place) => track.WaterLevelAt(place) - place.y;
    }
}
