using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Drives beside the road of the race circuit and gets into trouble there.</summary>
    public class LeavingTheRoadTests
    {
        const float East = 90f;
        const int LastPassed = 3;

        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        /// <summary>The road is straight for a while, from here to the east.</summary>
        static readonly Vector3 OnTheRoad = new Vector3(-32f, 0.75f, -37.7f);

        /// <summary>Nothing but grass, from here to the east.</summary>
        static readonly Vector3 OnTheGrass = new Vector3(-39f, 0.75f, -50f);

        Track track;
        Race race;
        Vehicle vehicle;
        Rigidbody body;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            body = vehicle.GetComponent<Rigidbody>();
            TestScene.StartRace(race);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Driving_beside_the_road_is_clearly_slower()
        {
            var road = SpeedAfter(3f, OnTheRoad, FullThrottle);
            var grass = SpeedAfter(3f, OnTheGrass, FullThrottle);

            TestContext.WriteLine($"{road:F1} m/s on the road, {grass:F1} m/s beside it");
            Assert.That(road, Is.GreaterThan(25f));
            Assert.That(grass, Is.LessThan(road * 0.6f));
            Assert.That(grass, Is.GreaterThan(road * 0.3f), "but fast enough to get back");
        }

        [Test]
        public void Coming_from_the_road_at_full_speed_does_not_help(
            [Values(0f, 1f)] float throttle)
        {
            var speed = SpeedAfter(1.2f, OnTheGrass, new VehicleInput { Throttle = throttle }, speedAtFirst: 26f);
            Assert.That(speed, Is.LessThan(15f));
        }

        [Test]
        public void A_fallen_Vehicle_is_Reset()
        {
            PassCheckpointsAndGetTo(new Vector3(0f, -6f, 0f));
            AssertIsResetAfterTwoSeconds(default);
        }

        [Test]
        public void A_Vehicle_that_falls_during_an_Ejection_can_be_driven_after_the_Reset()
        {
            PassCheckpointsAndGetTo(new Vector3(0f, -6f, 0f));
            Assert.That(vehicle.GetComponent<Ejection>().TryBegin(new Impact(ownSpeed: 20f, othersSpeed: 20f)), Is.True);
            AssertIsResetAfterTwoSeconds(FullThrottle);
            Assert.That(vehicle.IsDriverless, Is.False);
            Simulate(1f, FullThrottle);
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator A_Reset_happens_by_itself_while_the_game_is_running()
        {
            PassCheckpointsAndGetTo(new Vector3(0f, -6f, 0f));
            vehicle.GetComponent<PlayerControls>().enabled = true;
            TestScene.RestorePhysics();
            yield return new WaitForSeconds(1.5f);
            Assert.That(IsAtLastCheckpoint(), Is.False, "not yet");

            yield return new WaitForSeconds(1f);
            Assert.That(IsAtLastCheckpoint(), Is.True);
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.5f), "stands still");
        }

        [Test]
        public void An_overturned_Vehicle_is_Reset()
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            body.rotation = Quaternion.Euler(0f, East, 180f);
            // Wedged in, otherwise it would turn back onto its wheels by itself.
            body.constraints = RigidbodyConstraints.FreezeRotation;
            AssertIsResetAfterTwoSeconds(default);
        }

        [Test]
        public void A_stuck_Vehicle_is_Reset()
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            BlockTheWay(Vector3.right, room: 0.2f);
            AssertIsResetAfterTwoSeconds(FullThrottle);
        }

        [Test]
        public void Rocking_back_and_forth_in_a_tight_spot_does_not_prevent_the_Reset([Values(-1f, 0f)] float everyOtherThrottle)
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            BlockTheWay(Vector3.right, room: 0.2f);
            BlockTheWay(Vector3.left, room: 0.2f);

            var seconds = 0f;
            for (; seconds < 6f && !IsAtLastCheckpoint(); seconds += 0.6f)
            {
                Simulate(0.3f, FullThrottle);
                if (!IsAtLastCheckpoint()) Simulate(0.3f, new VehicleInput { Throttle = everyOtherThrottle });
            }
            Assert.That(seconds, Is.LessThan(5f));
        }

        [Test]
        public void A_worn_trigger_does_not_Reset_a_parked_Vehicle()
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            Simulate(5f, new VehicleInput { Throttle = 0.02f });
            Assert.That(Vector3.Distance(body.position, OnTheGrass), Is.LessThan(5f));
        }

        [Test]
        public void A_Vehicle_that_lands_on_its_roof_is_soon_back_on_its_wheels()
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            body.rotation = Quaternion.Euler(0f, East, 180f);
            Simulate(3f, default);
            Assert.That(Vector3.Angle(body.rotation * Vector3.up, Vector3.up), Is.LessThan(5f));
        }

        [Test]
        public void Vehicles_that_are_Reset_together_get_out_of_each_others_way()
        {
            var others = new[] { TestScene.Join(), TestScene.Join(), TestScene.Join() };
            PassCheckpointsAndGetTo(new Vector3(0f, -6f, 0f), others);
            for (var i = 0; i < others.Length; i++) TestScene.Place(others[i], new Vector3(6f * i + 6f, -6f, 0f), East);
            Simulate(2.3f, default);

            var places = others.Append(vehicle).Select(each => each.GetComponent<Rigidbody>().position).ToArray();
            foreach (var place in places)
            {
                Assert.That(Vector3.Distance(place, track.Checkpoints[LastPassed].Position), Is.LessThan(5f));
                Assert.That(places.Where(other => other != place).Min(other => Vector3.Distance(other, place)), Is.GreaterThan(2.4f));
            }
        }

        [Test]
        public void A_Vehicle_that_just_stands_there_is_not_Reset([Values] bool handbrake)
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            Simulate(4f, new VehicleInput { Throttle = handbrake ? 1f : 0f, Handbrake = handbrake });
            Assert.That(Vector3.Distance(body.position, OnTheGrass), Is.LessThan(1f));
        }

        [Test]
        public void After_a_Reset_the_Vehicle_can_drive_on_and_every_Checkpoint_counts()
        {
            PassCheckpointsAndGetTo(OnTheGrass);
            BlockTheWay(Vector3.right, room: 0.2f);
            Simulate(2.3f, FullThrottle);
            var next = track.Checkpoints[LastPassed + 1];
            for (var step = 0; step < 300 && race.ProgressOf(vehicle).CheckpointsPassed == LastPassed + 1; step++)
            {
                var angle = Vector3.SignedAngle(body.rotation * Vector3.forward, next.Position + next.Forward * 3f - body.position, Vector3.up);
                Simulate(TestScene.DeltaTime, new VehicleInput { Throttle = 0.4f, Steer = Mathf.Clamp(angle / 20f, -1f, 1f) });
            }

            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.EqualTo(LastPassed + 2));
            Assert.That(race.ProgressOf(vehicle).HasMissedCheckpoint, Is.False);
        }

        void AssertIsResetAfterTwoSeconds(VehicleInput input)
        {
            var checkpoint = track.Checkpoints[LastPassed];
            var before = race.ProgressOf(vehicle);

            var seconds = 0f;
            for (; seconds < 3f && !IsAtLastCheckpoint(); seconds += TestScene.DeltaTime) Simulate(TestScene.DeltaTime, input);

            // Getting stuck takes a moment, because the Vehicle has to come to rest first.
            Assert.That(seconds, Is.InRange(1.95f, 2.4f));
            Assert.That(Vector3.Angle(body.rotation * Vector3.forward, checkpoint.Forward), Is.LessThan(5f), "faces the right way");
            Assert.That(Vector3.Angle(body.rotation * Vector3.up, Vector3.up), Is.LessThan(5f), "stands on its wheels");
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(1f), "stands still");
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.EqualTo(before.CheckpointsPassed));
            Assert.That(race.ProgressOf(vehicle).CheckpointsGoneBack, Is.EqualTo(before.CheckpointsGoneBack));
            Assert.That(race.ProgressOf(vehicle).HasMissedCheckpoint, Is.False);
        }

        bool IsAtLastCheckpoint() => Vector3.Distance(body.position, track.Checkpoints[LastPassed].Position) < 2f;

        void BlockTheWay(Vector3 side, float room)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            wall.localScale = new Vector3(1f, 3f, 6f);
            wall.position = body.position + side * 20f;
            Physics.SyncTransforms();
            Assert.That(body.SweepTest(side, out var hit, 30f), Is.True);
            wall.position -= side * (hit.distance - room);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Passes them from the start line up to the last one that the tests expect to be Reset to. The way from
        /// there leads high above the Track, so that nothing else is passed.
        /// </summary>
        void PassCheckpointsAndGetTo(Vector3 place, params Vehicle[] others)
        {
            for (var i = 0; i <= LastPassed; i++)
                foreach (var metres in new[] { -1f, 1f })
                    Appear(track.Checkpoints[i].Position + track.Checkpoints[i].Forward * metres);
            Appear(body.position + Vector3.up * 50f);
            Appear(place + Vector3.up * 50f);
            TestScene.Place(vehicle, place, East);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.EqualTo(LastPassed + 1));
            Assert.That(race.ProgressOf(vehicle).CheckpointsGoneBack, Is.Zero);

            void Appear(Vector3 position)
            {
                foreach (var each in others.Append(vehicle)) each.GetComponent<Rigidbody>().position = position;
                race.Step(TestScene.DeltaTime);
            }
        }

        float SpeedAfter(float seconds, Vector3 start, VehicleInput input, float speedAtFirst = 0f)
        {
            TestScene.Place(vehicle, start, East);
            body.linearVelocity = Vector3.right * speedAtFirst;
            Simulate(seconds, input);
            return body.linearVelocity.magnitude;
        }

        void Simulate(float seconds, VehicleInput input)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / TestScene.DeltaTime); step++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
                race.Step(TestScene.DeltaTime);
            }
        }
    }
}
