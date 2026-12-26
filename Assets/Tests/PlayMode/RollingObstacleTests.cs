using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The moving Obstacles that roll: tumbleweeds along the road in the desert and rocks down the slope in the mountains.</summary>
    public class RollingObstacleTests
    {
        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator Tumbleweeds_get_around_the_Track_from_one_side_of_the_road_to_the_other()
        {
            yield return TestScene.Load("Desert", withObstacles: true);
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

        [UnityTest]
        public IEnumerator Rocks_roll_down_the_mountain_across_the_road_and_begin_at_the_top_again()
        {
            yield return TestScene.Load("Mountains", withObstacles: true);
            var track = Object.FindAnyObjectByType<Track>();
            var race = Object.FindAnyObjectByType<Race>();
            foreach (var loose in Object.FindObjectsByType<LooseObstacle>()) loose.gameObject.SetActive(false);
            var rocks = Object.FindObjectsByType<MovingObstacle>().Select(rock => rock.GetComponent<Rigidbody>()).ToArray();
            Assert.That(rocks.Length, Is.GreaterThanOrEqualTo(2));
            TestScene.Join();
            TestScene.WaitForGreen(race);
            race.Step(TestScene.DeltaTime);
            Physics.Simulate(TestScene.DeltaTime);
            var crossings = rocks.ToDictionary(rock => rock, _ => 0);
            var restarts = rocks.ToDictionary(rock => rock, _ => 0);
            for (var step = 0; step < 60 * 30; step++)
            {
                var before = rocks.Select(rock => rock.position).ToArray();
                race.Step(TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                for (var i = 0; i < rocks.Length; i++)
                {
                    var (from, to) = (before[i], rocks[i].position);
                    if (to.z > from.z + 1f)
                    {
                        restarts[rocks[i]]++;
                        Assert.That(to.y, Is.GreaterThan(from.y + 5f), $"from the foot of the mountain to the top, {from} to {to} in step {step}");
                        Assert.That(rocks[i].linearVelocity.magnitude, Is.LessThan(20f), "hits nothing on the way back up");
                        continue;
                    }
                    Assert.That(to.z, Is.LessThan(from.z), "down the mountain");
                    if (track.IsBesideRoad(GroundBelow(from)) && !track.IsBesideRoad(GroundBelow(to))) crossings[rocks[i]]++;
                }
            }
            Assert.That(crossings.Values, Is.All.GreaterThanOrEqualTo(4));
            Assert.That(restarts.Values, Is.All.GreaterThanOrEqualTo(1));

            Vector3 GroundBelow(Vector3 place) => new Vector3(place.x, track.Land.HeightNear(place.x, place.z), place.z);
        }
    }
}
