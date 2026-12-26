using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The moving Obstacles that roll: tumbleweeds in the desert and rocks in the mountains.</summary>
    [TestFixture("Desert"), TestFixture("Mountains")]
    public class RollingObstacleTests
    {
        readonly string scene;

        public RollingObstacleTests(string scene) => this.scene = scene;

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator Rolling_Obstacles_get_around_the_Track_from_one_side_of_the_road_to_the_other()
        {
            yield return TestScene.Load(scene, withObstacles: true);
            var track = Object.FindAnyObjectByType<Track>();
            var race = Object.FindAnyObjectByType<Race>();
            foreach (var loose in Object.FindObjectsByType<LooseObstacle>()) loose.gameObject.SetActive(false);
            var obstacles = Object.FindObjectsByType<MovingObstacle>();
            Assert.That(obstacles.Length, Is.EqualTo(3));
            Assert.That(obstacles.Select(one => one.StartsAt).Distinct().Count(), Is.EqualTo(3));
            var rolling = obstacles[0].GetComponent<Rigidbody>();
            var ball = rolling.transform.Find("Ball");
            TestScene.Join();
            TestScene.WaitForGreen(race);
            var start = track.NearestPoint(rolling.position);
            var (left, right) = (0f, 0f);
            for (var frame = 0; frame < 20 * 20; frame++)
            {
                var (place, turned) = (rolling.position, ball.rotation);
                for (var step = 0; step < 3; step++)
                {
                    race.Step(TestScene.DeltaTime);
                    Physics.Simulate(TestScene.DeltaTime);
                }
                yield return null;
                var lane = track.LaneOf(rolling.position, track.NearestPoint(rolling.position));
                (left, right) = (Mathf.Min(left, lane), Mathf.Max(right, lane));
                if (frame > 0 && Vector3.Distance(place, rolling.position) > 0.1f) Assert.That(Quaternion.Angle(turned, ball.rotation), Is.GreaterThan(3f), "rolls");
            }
            Assert.That((left, right), Is.EqualTo((-right, right)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) < 1f ? 0 : 1));
            Assert.That(right, Is.InRange(2f, track.RoadWidth / 2f - 1f));
            Assert.That(track.NearestPoint(rolling.position) - start, Is.Not.InRange(-60, 60), "far along the road");
        }
    }
}
