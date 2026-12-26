using System.Collections;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The Obstacles as they stand on the race circuit.</summary>
    public class ObstacleTests
    {
        const float VehicleWidth = 2.1f;

        Track track;
        Race race;
        Vehicle vehicle;
        Rigidbody body;
        LooseObstacle[] looseObstacles;
        MovingObstacle sweeper;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit", withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            looseObstacles = Object.FindObjectsByType<LooseObstacle>();
            sweeper = Object.FindAnyObjectByType<MovingObstacle>();
            vehicle = TestScene.Join();
            body = vehicle.GetComponent<Rigidbody>();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void There_are_cones_tyres_and_crates_but_not_more_than_the_network_can_bear()
        {
            Assert.That(looseObstacles.Select(obstacle => obstacle.name.Split(" (")[0]).Distinct(), Is.EquivalentTo(new[] { "Traffic Cone", "Tyre", "Crate" }));
            Assert.That(looseObstacles.Length, Is.LessThanOrEqualTo(LooseObstacle.Most));
            Assert.That(LooseObstacle.Most, Is.EqualTo(25), "as recorded in ADR 0001");
        }

        [Test]
        public void Loose_Obstacles_wait_where_they_were_put()
        {
            Simulate(4f, default);
            foreach (var obstacle in looseObstacles)
            {
                Assert.That(Vector3.Distance(obstacle.transform.position, obstacle.StartPose.position), Is.LessThan(0.15f), $"{obstacle.name} at {obstacle.StartPose.position}");
                Assert.That(obstacle.GetComponent<Rigidbody>().IsSleeping(), $"{obstacle.name} at {obstacle.StartPose.position} costs nothing");
                Assert.That(track.IsBesideRoad(obstacle.StartPose.position + Vector3.down * 0.5f), Is.False, "on the road");
            }
        }

        [Test]
        public void A_Loose_Obstacle_that_was_pushed_away_stays_there_until_the_Race_is_over()
        {
            TestScene.StartRace(race);
            sweeper.gameObject.SetActive(false);
            var crate = looseObstacles.Where(obstacle => obstacle.name.StartsWith("Crate")).OrderBy(obstacle => Vector3.Distance(obstacle.transform.position, body.position)).First();
            var towards = Vector3.ProjectOnPlane(crate.transform.position - body.position, Vector3.up).normalized;
            TestScene.Place(vehicle, crate.transform.position - towards * 6f + Vector3.up * 0.1f, Quaternion.LookRotation(towards).eulerAngles.y);
            Simulate(1.2f, new VehicleInput { Throttle = 1f });
            Simulate(4f, new VehicleInput { Handbrake = true });
            var landed = crate.transform.position;
            Assert.That(Vector3.Distance(landed, crate.StartPose.position), Is.GreaterThan(2f), "pushed away");

            Simulate(20f, new VehicleInput { Handbrake = true });
            Finish();
            while (race.Clock.Phase != RacePhase.Over) Simulate(1f, new VehicleInput { Handbrake = true });
            Assert.That(Vector3.Distance(crate.transform.position, landed), Is.LessThan(0.05f), "stays");
        }

        [Test]
        public void A_fixed_Obstacle_stops_a_Vehicle()
        {
            TestScene.StartRace(race);
            var block = GameObject.Find("Concrete Block").GetComponent<Rigidbody>();
            var (before, forward) = (block.position, block.rotation * Vector3.forward);
            foreach (var obstacle in looseObstacles) obstacle.gameObject.SetActive(false);
            TestScene.Place(vehicle, before - forward * 9f + Vector3.up * 0.75f, block.rotation.eulerAngles.y);
            // Not long enough for a Reset.
            Simulate(1.5f, new VehicleInput { Throttle = 1f });

            Assert.That(block.position, Is.EqualTo(before));
            Assert.That(Vector3.Dot(body.position - before, forward), Is.LessThan(0f), "in front of it");
        }

        [Test]
        public void There_is_always_room_for_a_Vehicle_to_pass()
        {
            const float Step = 0.1f;
            foreach (var obstacle in looseObstacles) obstacle.gameObject.SetActive(false);
            vehicle.gameObject.SetActive(false);
            var width = sweeper.GetComponent<BoxCollider>().size.x;
            var besideSweeper = Vector3.Dot(sweeper.transform.position - track.CentreLine[track.NearestPoint(sweeper.transform.position)], sweeper.transform.right);
            sweeper.gameObject.SetActive(false);
            Physics.SyncTransforms();
            for (var i = 0; i < track.CentreLine.Count; i++)
            {
                var widest = 0f;
                var room = 0f;
                for (var beside = -track.RoadWidth / 2f; beside <= track.RoadWidth / 2f; beside += Step)
                {
                    var pose = track.PoseAt(i, beside);
                    // The moving Obstacle can be beside any fixed one.
                    var isBlocked = Mathf.Abs(beside - besideSweeper) < width / 2f
                        || Physics.OverlapBox(pose.position + pose.up * 0.75f, new Vector3(Step / 2f, 0.3f, 2f), pose.rotation).Any(found => found.attachedRigidbody);
                    room = isBlocked ? 0f : room + Step;
                    widest = Mathf.Max(widest, room);
                }
                Assert.That(widest, Is.GreaterThan(VehicleWidth + 0.5f), $"{i} m after the start");
            }
        }

        [Test]
        public void Loose_Obstacles_side_by_side_across_the_whole_road_do_not_stop_a_Vehicle()
        {
            TestScene.StartRace(race);
            var crates = looseObstacles.OrderByDescending(obstacle => obstacle.GetComponent<Rigidbody>().mass).Take(7).ToArray();
            for (var i = 0; i < crates.Length; i++)
            {
                var pose = track.PoseAt(18f, (i - 3) * 1.4f);
                TestScene.Place(crates[i], pose.position + Vector3.up * 0.68f, pose.rotation.eulerAngles.y);
            }
            var start = track.PoseAt(6f, 0f);
            TestScene.Place(vehicle, start.position + Vector3.up * 0.75f, start.rotation.eulerAngles.y);
            Simulate(3f, new VehicleInput { Throttle = 1f });

            Assert.That(track.NearestPoint(body.position), Is.InRange(25, 100));
        }

        [Test]
        public void The_moving_Obstacle_sets_off_with_the_green_light_and_drives_around_the_whole_Track()
        {
            var start = sweeper.transform.position;
            Simulate(2f, default);
            Assert.That(Vector3.Distance(sweeper.transform.position, start), Is.LessThan(0.01f), "waits");

            TestScene.WaitForGreen(race);
            vehicle.gameObject.SetActive(false);
            var passed = new bool[track.Checkpoints.Count];
            for (var second = 0; second < 115; second++)
            {
                Simulate(1f, default);
                var place = sweeper.GetComponent<Rigidbody>().position;
                Assert.That(track.IsBesideRoad(place), Is.False, $"after {second} s");
                passed[track.NearestPoint(place) * passed.Length / track.CentreLine.Count] = true;
            }
            Assert.That(passed, Has.All.True);
        }

        [Test]
        public void The_moving_Obstacle_is_at_the_same_place_at_the_same_time_no_matter_what_came_before()
        {
            var moving = sweeper.GetComponent<Rigidbody>();
            for (var step = 1; step <= 60; step++) DriveSweeper(step * TestScene.DeltaTime);
            var expected = moving.position;

            // As if a correction started over from an earlier moment, and as if this PC joined late.
            for (var step = 40; step <= 60; step++) DriveSweeper(step * TestScene.DeltaTime);
            Assert.That(Vector3.Distance(moving.position, expected), Is.LessThan(0.001f), "repeated");
            DriveSweeper(30f);
            DriveSweeper(1f);
            Assert.That(Vector3.Distance(moving.position, expected), Is.LessThan(0.001f), "jumped");
            Assert.That(moving.linearVelocity.magnitude, Is.EqualTo(5f).Within(0.3f), "hits others at its own speed");
        }

        [Test]
        public void The_moving_Obstacle_pushes_a_Vehicle_out_of_its_way_without_flinging_it_off()
        {
            TestScene.StartRace(race);
            var ahead = sweeper.PoseAt(3f);
            TestScene.Place(vehicle, ahead.position + Vector3.up * 0.75f, ahead.rotation.eulerAngles.y + 60f);
            var fastest = 0f;
            for (var step = 0; step < 300; step++)
            {
                Simulate(TestScene.DeltaTime, default);
                fastest = Mathf.Max(fastest, body.linearVelocity.magnitude);
            }
            TestContext.WriteLine($"up to {fastest:F1} m/s");
            Assert.That(fastest, Is.InRange(2f, 12f));
            Assert.That(vehicle.IsOverturned, Is.False);
        }

        [Test]
        public void A_Reset_keeps_away_from_the_Obstacles([Values("Tyre", "Concrete Block")] string kind)
        {
            TestScene.StartRace(race);
            // On the first start place in reach, which a Vehicle returns to when it hasn't passed any Checkpoint.
            var checkpoint = track.Checkpoints[race.ProgressOf(vehicle).LastCheckpoint(race.Configuration)];
            var obstacle = Object.FindObjectsByType<Obstacle>().First(other => other.name.StartsWith(kind)).transform;
            obstacle.position = obstacle.GetComponent<Rigidbody>().position = checkpoint.Position - checkpoint.Right * 1.3f + Vector3.up * 0.2f;
            TestScene.Place(vehicle, checkpoint.Position + checkpoint.Forward * 4f + Vector3.up, 0f);
            body.rotation = vehicle.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
            for (var step = 0; step < 600 && vehicle.IsOverturned; step++) race.Step(TestScene.DeltaTime);

            Assert.That(vehicle.IsOverturned, Is.False, "was Reset");
            Assert.That(Vector3.Distance(body.position, obstacle.position), Is.GreaterThan(2f));
        }

        void DriveSweeper(double seconds)
        {
            sweeper.DriveTo(seconds);
            Physics.Simulate(TestScene.DeltaTime);
        }

        /// <summary>Takes the Vehicle past every other Checkpoint in the right order, which is just enough.</summary>
        void Finish()
        {
            for (var next = race.DueCheckpointOf(vehicle); next != null; next = race.DueCheckpointOf(vehicle))
            {
                var checkpoint = track.Checkpoints[next.Value];
                foreach (var metres in new[] { -1f, 1f })
                {
                    // High above everything that stands there.
                    vehicle.PlaceAt(checkpoint.Position + checkpoint.Forward * metres + Vector3.up * 2f, Quaternion.LookRotation(checkpoint.Forward));
                    race.Step(TestScene.DeltaTime);
                }
            }
            var aside = track.PoseAt(200f, 3.5f);
            vehicle.PlaceAt(aside.position + Vector3.up * 0.75f, aside.rotation);
        }

        void Simulate(float seconds, VehicleInput input)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / TestScene.DeltaTime); step++)
            {
                race.Step(TestScene.DeltaTime);
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
            }
        }
    }
}
