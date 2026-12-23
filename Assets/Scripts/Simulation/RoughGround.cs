using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Ground that slows Vehicles down wherever the road of the Track does not cover it.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class RoughGround : MonoBehaviour
    {
        [SerializeField] Track track;

        public bool IsRoughAt(Vector3 place) => track.IsBesideRoad(place);
    }
}
