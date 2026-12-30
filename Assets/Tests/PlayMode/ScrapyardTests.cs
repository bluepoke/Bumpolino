using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What is special about the scrapyard: its hill, its scrap and the crane.</summary>
    public class ScrapyardTests
    {
        const float RadiusOfHill = 11.5f;

        // m
        const float WidthOfVehicle = 2.2f;

        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Derby derby;
        Arena arena;
        SwingingWreck wreck;

        [UnitySetUp]
        public IEnumerator LoadScrapyard()
        {
            yield return TestScene.Load("Scrapyard", withObstacles: true);
            TestScene.LeaveOutPowerUpCrates();
            derby = Object.FindAnyObjectByType<Derby>();
            arena = derby.Arena;
            wreck = Object.FindAnyObjectByType<SwingingWreck>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Restore() => TestScene.RestorePhysics();

        [Test]
        public void The_hill_can_be_driven_up_from_all_sides()
        {
            LeaveOutObstacles();
            var vehicle = TestScene.Join();
            TestScene.StartRace(derby);
            var height = HeightOf(arena.Middle);
            Assert.That(height, Is.GreaterThan(1.5f));
            for (var way = 0; way < 16; way++)
            {
                var from = Quaternion.Euler(0f, way * 22.5f, 0f) * Vector3.back * (RadiusOfHill + 1f);
                TestScene.Place(vehicle, arena.Middle + from + Vector3.up * TestScene.RideHeight, way * 22.5f);
                var seconds = 0f;
                for (; vehicle.transform.position.y < height + 0.4f; seconds += TestScene.DeltaTime)
                {
                    Assert.That(seconds, Is.LessThan(3f), $"doesn't get up from {from}");
                    Step((vehicle, FullThrottle));
                }
            }
        }

        [Test]
        public void Only_whoever_is_fast_takes_off_at_the_top([Values(10f, 30f)] float speed)
        {
            LeaveOutObstacles();
            var vehicle = TestScene.Join();
            TestScene.StartRace(derby);
            TestScene.Place(vehicle, arena.Middle + new Vector3(0f, TestScene.RideHeight, -RadiusOfHill - 3f), 0f);
            vehicle.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * speed;
            var (secondsInAir, highest) = (0f, 0f);
            while (vehicle.transform.position.z < RadiusOfHill + 4f)
            {
                Step((vehicle, new VehicleInput { Throttle = speed > 20f ? 1f : 0.3f }));
                if (vehicle.IsGrounded) continue;
                secondsInAir += TestScene.DeltaTime;
                highest = Mathf.Max(highest, vehicle.transform.position.y - HeightOf(vehicle.transform.position));
            }
            TestContext.WriteLine($"{speed} m/s: {secondsInAir:F2} s in the air, up to {highest:F1} m");
            Assert.That(vehicle.IsOverturned, Is.False);
            if (speed > 20f) Assert.That(secondsInAir, Is.InRange(0.3f, 1.5f));
            else Assert.That(secondsInAir, Is.LessThan(0.1f));
        }

        [Test]
        public void The_hill_hides_nobody_behind_it()
        {
            var view = Camera.main;
            var towardsView = -view.GetComponent<SharedZoom>().FullTrackView.forward;
            var hill = GameObject.Find("Hill").GetComponent<Collider>();
            for (var way = 0; way < 16; way++)
                for (var metres = 1f; metres < 20f; metres++)
                {
                    var place = arena.Middle + Quaternion.Euler(0f, way * 22.5f, 0f) * Vector3.forward * metres;
                    place.y = HeightOf(place) + 0.2f;
                    Assert.That(hill.Raycast(new Ray(place, towardsView), out _, 200f), Is.False, $"hides {place}");
                }
        }

        [Test]
        public void Two_Vehicles_fit_between_any_two_wrecks_and_between_them_and_the_fence()
        {
            var shapes = Object.FindObjectsByType<FixedObstacle>().Select(obstacle => obstacle.GetComponent<Collider>()).ToArray();
            Assert.That(shapes.Length, Is.InRange(4, 10));
            foreach (var one in shapes)
            {
                Assert.That(arena.RoomAt(Flat(one.ClosestPoint(one.bounds.center + (one.bounds.center - arena.Middle).normalized * 20f))), Is.GreaterThan(2.5f * WidthOfVehicle), one.name);
                foreach (var other in shapes.Where(other => other != one))
                {
                    var nearest = other.ClosestPoint(one.ClosestPoint(other.bounds.center));
                    Assert.That(Vector3.Distance(Flat(one.ClosestPoint(nearest)), Flat(nearest)), Is.GreaterThan(2.5f * WidthOfVehicle), $"{one.name} and {other.name}");
                }
            }
        }

        [Test]
        public void Small_scrap_of_several_kinds_lies_around_but_not_too_much()
        {
            var loose = Object.FindObjectsByType<LooseObstacle>();
            Assert.That(loose.Length, Is.InRange(15, 25));
            Assert.That(loose.Select(one => one.NetworkVersion).Distinct().Count(), Is.GreaterThanOrEqualTo(3));
            Assert.That(loose.Select(one => one.NetworkVersion), Has.All.Not.Null);
        }

        [Test]
        public void The_crane_always_swings_the_same_way_with_room_for_everybody_on_both_sides()
        {
            var size = wreck.GetComponent<BoxCollider>().size;
            LooseObstaclesLeaveTheWay();
            wreck.gameObject.SetActive(false);
            for (var seconds = 0f; seconds < wreck.SecondsOfRound; seconds += 0.1f)
            {
                var pose = wreck.PoseAt((double)seconds);
                Assert.That(Vector3.Distance(wreck.PoseAt((double)seconds + 7 * wreck.SecondsOfRound).position, pose.position), Is.LessThan(0.02f), "same rhythm");
                Assert.That(pose.position.y - size.y / 2f, Is.InRange(0.1f, 0.6f), "just above the ground");
                Assert.That(arena.RoomAt(Flat(pose.position)) - size.z / 2f, Is.GreaterThan(1.4f * WidthOfVehicle), "nobody is caught at the fence");
                var room = new Vector3(size.x / 2f + 1.4f * WidthOfVehicle, 0.3f, size.z / 2f + 1.4f * WidthOfVehicle);
                Assert.That(Physics.OverlapBox(pose.position, room, pose.rotation).Where(other => other.GetComponent<Obstacle>()).Select(other => other.name), Is.Empty, $"after {seconds} s nobody is caught at a wreck");
            }
        }

        [Test]
        public void Nobody_who_stands_where_they_start_is_hit_by_the_crane()
        {
            var starts = Enumerable.Range(0, Contest.StartPlaces).Select(_ => TestScene.JoinFromElsewhere(derby).transform.position).ToArray();
            for (var seconds = 0f; seconds < wreck.SecondsOfRound; seconds += 0.1f)
                Assert.That(starts.Min(start => Vector3.Distance(Flat(start), Flat(wreck.PoseAt((double)seconds).position))), Is.GreaterThan(4f));
        }

        [Test]
        public void Whoever_stands_in_the_way_of_the_crane_is_pushed_away([Values(0f, 45f, 90f, 135f)] float heading)
        {
            LooseObstaclesLeaveTheWay();
            var vehicle = TestScene.Join();
            TestScene.StartRace(derby);
            var start = Flat(wreck.PoseAt(0f).position);
            TestScene.Place(vehicle, start + Vector3.up * TestScene.RideHeight, heading);
            // Two rounds, during which nobody drives away.
            for (var seconds = 0f; seconds < 2f * wreck.SecondsOfRound; seconds += TestScene.DeltaTime) Step((vehicle, default));

            Assert.That(Vector3.Distance(Flat(vehicle.transform.position), start), Is.GreaterThan(3f));
            Assert.That(arena.RoomAt(vehicle.transform.position), Is.GreaterThan(1f));
            var touched = Physics.OverlapBox(vehicle.transform.position, new Vector3(1f, 0.3f, 1.7f), vehicle.transform.rotation).Where(shape => shape.GetComponentInParent<Obstacle>());
            Assert.That(touched, Is.Empty, "is free to drive on");
        }

        [Test]
        public void Driving_against_the_wreck_on_the_crane_is_a_Crash_that_nobody_has_caused()
        {
            LooseObstaclesLeaveTheWay();
            var vehicle = TestScene.Join();
            TestScene.StartRace(derby);
            var causes = new List<Vehicle>();
            vehicle.GetComponent<BumpCounter>().Crashed += causes.Add;
            while (Vector3.Distance(wreck.transform.position, wreck.PoseAt(0f).position) > 1f) LetTimePass();
            var (from, to) = (Flat(wreck.PoseIn(0.4f).position), Flat(wreck.PoseIn(0.8f).position));
            var against = (from - to).normalized;
            TestScene.Place(vehicle, from - against * 8f + Vector3.up * TestScene.RideHeight, Quaternion.LookRotation(against).eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = against * 20f;
            for (var seconds = 0f; seconds < 1f; seconds += TestScene.DeltaTime) Step((vehicle, default));

            Assert.That(causes, Is.EqualTo(new Vehicle[] { null }));
            Assert.That(derby.ScoreOf(vehicle).Points, Is.Zero);

            void LetTimePass()
            {
                derby.Step(TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
            }
        }

        [Test]
        public void The_dirt_takes_ruts_but_slows_nobody_down()
        {
            LeaveOutObstacles();
            var vehicle = TestScene.Join();
            TestScene.StartRace(derby);
            TestScene.Place(vehicle, arena.Middle + new Vector3(-28f, TestScene.RideHeight, -16f), 90f);
            var marks = Object.FindAnyObjectByType<TyreMarks>();
            for (var i = 0; i < 120; i++)
            {
                Step((vehicle, FullThrottle));
                marks.SendMessage("LateUpdate");
                Assert.That(vehicle.IsBesideRoad, Is.False);
            }
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(20f));
            Assert.That(marks.Count, Is.GreaterThan(100), "of four wheels");
        }

        /// <summary>The Obstacles that move by themselves are driven by the Derby.</summary>
        void Step((Vehicle vehicle, VehicleInput input) driven)
        {
            derby.Step(TestScene.DeltaTime);
            TestScene.Simulate(TestScene.DeltaTime, driven);
        }

        static void LeaveOutObstacles()
        {
            GameObject.Find("Obstacles").SetActive(false);
            Physics.SyncTransforms();
        }

        static void LooseObstaclesLeaveTheWay()
        {
            foreach (var loose in Object.FindObjectsByType<LooseObstacle>()) loose.gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        static float HeightOf(Vector3 place) => Ground.At(new Vector3(place.x, 6f, place.z))?.point.y ?? 0f;

        static Vector3 Flat(Vector3 place) => new Vector3(place.x, 0f, place.z);
    }
}
