using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Drives a moving Obstacle in a network game. In a Race it sets off when the light turns
    /// green, and without one when the game begins. Every PC knows the time since then and with it where the Obstacle is.</summary>
    [RequireComponent(typeof(MovingObstacle))]
    public sealed partial class NetworkMovingObstacle : GhostBehaviour
    {
        MovingObstacle obstacle;
        Race race;

        public override void Awake()
        {
            base.Awake();
            obstacle = GetComponent<MovingObstacle>();
            race = FindAnyObjectByType<Race>();
        }

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            var seconds = race ? race.SecondsSinceGreen : Netcode.Tick.TickIndexForValidTick * (double)context.TickedDeltaTime;
            // Netcode doesn't put it back when it starts over to correct a prediction.
            obstacle.StartFromBefore(seconds);
            var pose = obstacle.PoseAt(seconds);
            // Netcode moves the body to wherever the transform is and overrides what the body was told.
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
