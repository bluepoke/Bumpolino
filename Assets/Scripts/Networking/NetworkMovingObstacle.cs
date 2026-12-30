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

        TimedObstacle obstacle;
        Contest race;

        public override void Awake()
        {
            base.Awake();
            obstacle = GetComponent<TimedObstacle>();
            race = FindAnyObjectByType<Contest>();
        }

        /// <summary>Takes the place of one in the scene. Only for the Host.</summary>
        public void TakePlaceOf(MovingObstacle other)
        {
            startsAt.Value = other.StartsAt;
            route.Value = other.RouteNumber;
            TakeOnWay();
        }

        void TakeOnWay()
        {
            if (obstacle is not MovingObstacle moving) return;
            moving.StartsAt = startsAt.Value;
            moving.RouteNumber = route.Value;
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
