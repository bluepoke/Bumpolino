using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Drives a moving Obstacle in a network game. Every PC knows the tick and with it where the Obstacle is.</summary>
    [RequireComponent(typeof(MovingObstacle))]
    public sealed partial class NetworkMovingObstacle : GhostBehaviour
    {
        MovingObstacle obstacle;

        public override void Awake()
        {
            base.Awake();
            obstacle = GetComponent<MovingObstacle>();
        }

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            var seconds = Netcode.Tick.TickIndexForValidTick * (double)context.TickedDeltaTime;
            // Netcode doesn't put it back when it starts over to correct a prediction.
            obstacle.StartFromBefore(seconds);
            var pose = obstacle.PoseAt(seconds);
            // Netcode moves the body to wherever the transform is and overrides what the body was told.
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
