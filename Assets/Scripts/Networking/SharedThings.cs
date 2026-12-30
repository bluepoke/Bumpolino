using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// The loose and moving Obstacles, the Power-Up Crates and the Ball of a scene. In a network game others take their places,
    /// which the Host shares with all PCs.
    /// </summary>
    sealed class SharedThings
    {
        readonly (GameObject thing, GameObject networkVersion, Pose pose)[] things;

        public SharedThings() => things = Object.FindObjectsByType<Obstacle>()
            .Select(obstacle => (obstacle.gameObject, obstacle.NetworkVersion, obstacle.StartPose))
            .Concat(Object.FindObjectsByType<PowerUpCrate>().Select(crate => (crate.gameObject, crate.NetworkVersion, new Pose(crate.transform.position, crate.transform.rotation))))
            .Concat(Object.FindObjectsByType<Ball>().Select(ball => (ball.gameObject, ball.NetworkVersion, new Pose(ball.transform.position, ball.transform.rotation))))
            .Where(thing => thing.NetworkVersion).ToArray();

        /// <summary>Shows or hides the ones of the scene.</summary>
        public void Show(bool visible)
        {
            foreach (var (thing, _, _) in things)
                // They are gone already if the scene is being closed.
                if (thing) thing.SetActive(visible);
        }

        /// <summary>Puts up those for all PCs. Only for the Host.</summary>
        /// <returns>The Obstacles among them.</returns>
        public IReadOnlyList<Transform> Share() => things
            .Select(it => ShareOne(it.thing, it.networkVersion, it.pose))
            .Where(shared => shared.GetComponent<Obstacle>()).Select(shared => shared.transform).ToArray();

        static GameObject ShareOne(GameObject thing, GameObject networkVersion, Pose pose)
        {
            var shared = Object.Instantiate(networkVersion, pose.position, pose.rotation);
            if (thing.TryGetComponent<MovingObstacle>(out var moving)) shared.GetComponent<NetworkMovingObstacle>().TakePlaceOf(moving);
            return shared;
        }
    }
}
