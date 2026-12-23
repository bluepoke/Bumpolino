using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A small Obstacle that Vehicles push away. It stays where it lands.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LooseObstacle : MonoBehaviour
    {
        [SerializeField, Tooltip("Takes its place in a network game")]
        GameObject networkVersion;

        public GameObject NetworkVersion => networkVersion;

        /// <summary>Where it stood before anybody pushed it.</summary>
        public Pose StartPose { get; private set; }

        void Awake() => StartPose = new Pose(transform.position, transform.rotation);
    }
}
