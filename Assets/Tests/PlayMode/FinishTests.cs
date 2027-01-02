using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>How the Players notice that they have finished.</summary>
    public class FinishTests
    {
        Track track;
        Race race;
        Vehicle first;
        Vehicle second;
        ParticleSystem confetti;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            race.Laps = 1;
            first = TestScene.Join();
            second = TestScene.Join();
            confetti = Object.FindAnyObjectByType<FinishConfetti>().GetComponent<ParticleSystem>();
            TestScene.StartRace(race);
            Time.captureDeltaTime = 0.05f;
            for (var i = 0; i < 20; i++) yield return null;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator The_number_becomes_a_large_badge()
        {
            var numbers = TestScene.Screen.Query<Label>("place").ToList();
            Assert.That(numbers.Any(number => number.ClassListContains("finished")), Is.False);
            var small = numbers[1].layout.width;

            Finish(second);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That(numbers[1].ClassListContains("finished"), Is.True);
            Assert.That(numbers[1].ClassListContains("gold"), Is.True);
            Assert.That(numbers[1].text, Is.EqualTo(Texts.Get("position.1")));
            Assert.That(numbers[1].layout.width, Is.GreaterThan(1.5f * small));
            Assert.That(numbers[1].resolvedStyle.scale.value.x, Is.GreaterThan(1.3f), "it jumps at first");
            Assert.That(numbers[0].ClassListContains("finished"), Is.False, "the other one is still on the way");
        }

        [UnityTest]
        public IEnumerator Whoever_finishes_last_sees_the_badge_too()
        {
            Finish(second);
            Finish(first);
            for (var i = 0; i < 3; i++) yield return null;
            race.Step(TestScene.DeltaTime);
            yield return null;
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            var number = TestScene.Screen.Query<Label>("place").ToList()[0];
            Assert.That(number.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(number.ClassListContains("silver"), Is.True);
        }

        [UnityTest]
        public IEnumerator Two_cannons_fire_confetti_one_after_the_other_but_only_for_the_winner()
        {
            var shots = new List<float>();
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, _) =>
            {
                if (sound == Sound.ConfettiCannon) shots.Add(Time.time);
            };
            Assert.That(confetti.particleCount, Is.Zero);
            Finish(second);
            yield return null;
            Assert.That(shots.Count, Is.EqualTo(1));
            var afterFirst = confetti.particleCount;
            yield return new WaitForSeconds(0.6f);
            Assert.That(shots.Count, Is.EqualTo(2));
            Assert.That(shots[1] - shots[0], Is.InRange(0.2f, 0.6f));
            Assert.That(confetti.particleCount, Is.GreaterThan(afterFirst + 100));
            yield return new WaitForSeconds(4.5f);
            Assert.That(confetti.particleCount, Is.Zero, "it is gone after a while");

            Finish(first);
            yield return new WaitForSeconds(0.6f);
            Assert.That(shots.Count, Is.EqualTo(2), "nothing for the others");
            Assert.That(confetti.particleCount, Is.InRange(1, 100), "but a little around the Vehicle");
        }

        [UnityTest]
        public IEnumerator The_camera_shows_from_the_front_how_a_Player_wins()
        {
            var view = Camera.main;
            var line = track.Checkpoints[0];
            Bring(second, metresBeforeLine: 70f);
            yield return null;
            Assert.That(Vector3.Dot(view.transform.forward, line.Forward), Is.GreaterThan(-0.3f), "still far away");

            Bring(second, metresBeforeLine: 22f);
            while (!race.ProgressOf(second).HasFinished) yield return Drive(second);
            for (var i = 0; i < 4; i++) yield return Drive(second);
            Assert.That(Vector3.Dot(view.transform.forward, line.Forward), Is.LessThan(-0.9f), "from the front");
            AssertVisible(view, second.transform.position);
            foreach (var side in new[] { -1f, 1f }) AssertVisible(view, line.Position + line.Right * (side * track.RoadWidth / 2f) + Vector3.up * 2f);

            for (var i = 0; i < 60; i++) yield return Drive(second);
            Assert.That(Object.FindAnyObjectByType<FinishView>().IsShowing, Is.False);
            Assert.That(Vector3.Dot(view.transform.forward, line.Forward), Is.GreaterThan(-0.3f), "back again");
        }

        [UnityTest]
        public IEnumerator The_camera_stays_with_the_others_when_somebody_finishes_second()
        {
            Finish(second);
            Bring(first, metresBeforeLine: 22f);
            while (!race.ProgressOf(first).HasFinished)
            {
                yield return Drive(first);
                Assert.That(Object.FindAnyObjectByType<FinishView>().IsShowing, Is.False);
            }
        }

        static void AssertVisible(Camera view, Vector3 place)
        {
            var seen = view.WorldToViewportPoint(place);
            Assert.That(seen.z, Is.GreaterThan(0f));
            Assert.That(seen.x, Is.InRange(0f, 1f));
            Assert.That(seen.y, Is.InRange(0f, 1f));
        }

        IEnumerator Drive(Vehicle vehicle)
        {
            TestScene.Simulate(Time.captureDeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));
            race.Step(Time.captureDeltaTime);
            yield return null;
        }

        /// <summary>Through all Checkpoints of the last lap, and on towards the finish line.</summary>
        void Bring(Vehicle vehicle, float metresBeforeLine)
        {
            var count = track.CentreLine.Count;
            for (var i = race.ProgressOf(vehicle).CheckpointsPassed == 0 ? -1 : count - 80; i <= count - metresBeforeLine; i++)
            {
                TestScene.Place(vehicle, track.CentreLine[(i + count) % count] + Vector3.up * 0.75f, heading: 0f);
                race.Step(0.0001f);
            }
            var line = track.Checkpoints[0];
            TestScene.Place(vehicle, line.Position - line.Forward * metresBeforeLine + Vector3.up * 0.75f, Quaternion.LookRotation(line.Forward).eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = line.Forward * 20f;
        }

        /// <summary>Along the middle of the road from the start line on until it is there.</summary>
        void Finish(Vehicle vehicle)
        {
            for (var i = -1; !race.ProgressOf(vehicle).HasFinished; i++)
            {
                Assert.That(i, Is.LessThan(track.CentreLine.Count + 20));
                TestScene.Place(vehicle, track.CentreLine[(i + track.CentreLine.Count) % track.CentreLine.Count] + Vector3.up * 0.75f, heading: 0f);
                race.Step(0.0001f);
            }
        }
    }
}
