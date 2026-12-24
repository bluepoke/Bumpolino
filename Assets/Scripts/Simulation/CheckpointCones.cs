using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Puts a Loose Obstacle at each end of every Checkpoint, so that Players see where they have to pass.</summary>
    [RequireComponent(typeof(Track))]
    public sealed class CheckpointCones : MonoBehaviour
    {
        // Leaves the whole width of the road free.
        const float MetresBesideRoad = 0.5f;

        [SerializeField] LooseObstacle cone;

        void Awake()
        {
            var track = GetComponent<Track>();
            foreach (var checkpoint in track.Checkpoints)
            {
                var right = Vector3.Cross(Vector3.up, checkpoint.Forward).normalized;
                for (var side = -1; side <= 1; side += 2)
                    Instantiate(cone, checkpoint.Position + right * (side * (track.RoadWidth / 2f + MetresBesideRoad)), Quaternion.LookRotation(checkpoint.Forward));
            }
        }
    }
}
