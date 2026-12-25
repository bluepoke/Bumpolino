using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Tells Vehicles where the ground is rough, because the road does not cover it, and where it is wet.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TrackSurface : MonoBehaviour
    {
        [SerializeField] Track track;

        public bool IsRoughAt(Vector3 place) => track.IsBesideRoad(place);

        public bool IsWetAt(Vector3 place) => track.IsInPuddle(place);
    }
}
