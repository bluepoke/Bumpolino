using System.Collections;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What the tyres leave behind on the road and on the grass.</summary>
    public class TyreMarkTests
    {
        Track track;
        TyreMarks marks;
        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            marks = track.GetComponent<TyreMarks>();
            vehicle = TestScene.Join();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            Time.captureDeltaTime = 0.05f;
            // Until the new Vehicle was noticed.
            for (var i = 0; i < 15; i++) yield return null;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Driving_straight_ahead_leaves_none_on_the_road()
        {
            Place(track.PoseAt(8f, 1f), 15f);
            yield return Drive(new VehicleInput { Throttle = 1f }, 1f);
            Assert.That(marks.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Drifting_leaves_rubber_on_the_road()
        {
            Place(track.PoseAt(8f, 1f), 20f);
            yield return Drive(new VehicleInput { Steer = 1f, Handbrake = true }, 0.6f);
            Assert.That(track.IsBesideRoad(vehicle.transform.position), Is.False);
            Assert.That(marks.Count, Is.GreaterThan(8));
        }

        [UnityTest]
        public IEnumerator Driving_on_the_grass_leaves_ruts()
        {
            // The meadow south of the start.
            var place = Ground.At(new Vector3(-60f, 2f, -60f)).Value.point;
            Place(new Pose(place, Quaternion.Euler(0f, 90f, 0f)), 8f);
            Assert.That(track.IsBesideRoad(vehicle.transform.position), Is.True);
            yield return Drive(new VehicleInput { Throttle = 1f }, 1f);
            Assert.That(marks.Count, Is.GreaterThan(30), "four wheels, a piece about every half metre");

            var before = marks.Count;
            yield return null;
            yield return null;
            Assert.That(marks.Count, Is.EqualTo(before), "stay as they are");
        }

        [UnityTest]
        public IEnumerator Being_put_somewhere_else_leaves_none_in_between()
        {
            var place = Ground.At(new Vector3(-60f, 2f, -60f)).Value.point;
            Place(new Pose(place, Quaternion.Euler(0f, 90f, 0f)), 8f);
            yield return Drive(new VehicleInput { Throttle = 1f }, 0.5f);
            var before = marks.Count;
            Place(track.PoseAt(8f, 1f), 0f);
            yield return Drive(default, 0.2f);
            Assert.That(marks.Count, Is.EqualTo(before));
        }

        void Place(Pose pose, float speed)
        {
            TestScene.Place(vehicle, pose.position + Vector3.up * 0.75f, pose.rotation.eulerAngles.y);
            TestScene.Simulate(0.2f, (vehicle, default));
            vehicle.GetComponent<Rigidbody>().linearVelocity = pose.rotation * Vector3.forward * speed;
        }

        IEnumerator Drive(VehicleInput input, float seconds)
        {
            for (var passed = 0f; passed < seconds; passed += 0.05f)
            {
                TestScene.Simulate(0.05f, (vehicle, input));
                yield return null;
            }
        }
    }
}
