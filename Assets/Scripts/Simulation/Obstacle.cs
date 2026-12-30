using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Something on a Track or in an Arena that Vehicles can collide with.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public abstract class Obstacle : MonoBehaviour
    {
        [SerializeField, Tooltip("Takes its place in a network game. None if it never moves, so that the PCs don't have to share it")]
        GameObject networkVersion;

        public GameObject NetworkVersion => networkVersion;

        /// <summary>Where it stood in the beginning.</summary>
        public Pose StartPose { get; private set; }

        protected virtual void Awake() => StartPose = new Pose(transform.position, transform.rotation);
    }
}
