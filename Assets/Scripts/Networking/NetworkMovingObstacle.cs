using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Drives a moving Obstacle in a network game. In a Race or a Derby it sets off when the light
    /// turns green, and without one when the game begins. Every PC knows the time since then and with it where the Obstacle is.</summary>
    [RequireComponent(typeof(TimedObstacle))]
    public sealed partial class NetworkMovingObstacle : GhostBehaviour
    {
        // Several of a kind come from the same prefab. Only for those that move around a Track.
        GhostField<float> startsAt;
        GhostField<int> route;

        // Only for cannonballs.
        GhostField<int> shot;

        TimedObstacle obstacle;
        Contest race;

        public override void Awake()
        {
            base.Awake();
            obstacle = GetComponent<TimedObstacle>();
            race = FindAnyObjectByType<Contest>();
        }

        /// <summary>Takes the place of one in the scene. Only for the Host.</summary>
        public void TakePlaceOf(TimedObstacle other)
        {
            if (other is MovingObstacle moving) (startsAt.Value, route.Value) = (moving.StartsAt, moving.RouteNumber);
            if (other is Cannonball ball) shot.Value = ball.Shot;
            TakeOnWay();
        }

        void TakeOnWay()
        {
            if (obstacle is MovingObstacle moving) (moving.StartsAt, moving.RouteNumber) = (startsAt.Value, route.Value);
            if (obstacle is Cannonball ball) ball.Shot = shot.Value;
        }

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            TakeOnWay();
            var seconds = race ? race.SecondsSinceGreen : Netcode.Tick.TickIndexForValidTick * (double)context.TickedDeltaTime;
            // Netcode doesn't put it back when it starts over to correct a prediction.
            obstacle.StartFromBefore(seconds);
            var pose = obstacle.PoseAt(seconds);
            // Netcode moves the body to wherever the transform is and overrides what the body was told.
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
