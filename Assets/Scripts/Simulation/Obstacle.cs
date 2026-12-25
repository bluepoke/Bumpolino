using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>An Obstacle that does not stay in its place, so that the PCs in a network game have to share it.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public abstract class Obstacle : MonoBehaviour
    {
        [SerializeField, Tooltip("Takes its place in a network game")]
        GameObject networkVersion;

        public GameObject NetworkVersion => networkVersion;

        /// <summary>Where it stood in the beginning.</summary>
        public Pose StartPose { get; private set; }

        protected virtual void Awake() => StartPose = new Pose(transform.position, transform.rotation);
    }
}
