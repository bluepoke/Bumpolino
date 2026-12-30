using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Two Vehicles swap places in a Race on the race circuit, faster than real time.</summary>
    public class SwapTests
    {
        static readonly VehicleInput UsePowerUp = new VehicleInput { Throttle = 1f, UsePowerUp = true };
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Track track;
        Race race;
        Vehicle user;
        Vehicle ahead;
        (Motion user, Motion ahead) justBefore;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuitWithTwoVehicles()
        {
            yield return TestScene.Load("RaceCircuit", withRefuelling: true);
            TestScene.LeaveOutPowerUpCrates();
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            (user, ahead) = (TestScene.Join(), TestScene.Join());
            TestScene.StartRace(race);
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Both_take_over_place_direction_and_speed_of_the_other_and_keep_what_is_theirs()
        {
            Pass(user, 0, 30);
            Pass(ahead, 0, 45);
            Settle((user, 30f, -2f), (ahead, 45f, 2f));
            var fuel = (race.ProgressOf(user).FuelUsed, race.ProgressOf(ahead).FuelUsed);
            ahead.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            Move(user, 8f, turnedBy: 0f);
            Move(ahead, 15f, turnedBy: 20f);
            Swap();
            AssertIsAt(user, justBefore.ahead);
            AssertIsAt(ahead, justBefore.user);
            Assert.That(race.Standings, Is.EqualTo(new[] { user, ahead }));
            Assert.That(Carried(user), Is.EqualTo(PowerUp.None), "is used");
            Assert.That(Carried(ahead), Is.EqualTo(PowerUp.Turbo));
            Assert.That(race.ProgressOf(user).FuelUsed, Is.EqualTo(fuel.Item1).Within(0.002f));
            Assert.That(race.ProgressOf(ahead).FuelUsed, Is.EqualTo(fuel.Item2).Within(0.002f));
            Assert.That(race.CountsOf(user).PowerUpsUsed, Is.EqualTo(1));
        }

        [Test]
        public void It_is_no_Bump_even_bumper_to_bumper_and_nobody_is_pushed([Values(4.1f, 5f, 12f, 38f)] float metres)
        {
            Pass(user, 0, 30);
            Pass(ahead, 0, 30 + Mathf.RoundToInt(metres));
            Settle((user, 30f, 0f), (ahead, 30f + metres, 0f));
            foreach (var vehicle in new[] { user, ahead }) Move(vehicle, 14f, turnedBy: 0f);
            Swap();
            for (var i = 0; i < 60; i++)
            {
                Step((user, FullThrottle), (ahead, FullThrottle));
                foreach (var vehicle in new[] { user, ahead })
                {
                    Assert.That(vehicle.IsGrounded, Is.True);
                    Assert.That(vehicle.GetComponent<Rigidbody>().linearVelocity.magnitude, Is.InRange(13f, 27f));
                }
            }
            foreach (var vehicle in new[] { user, ahead })
            {
                var counts = race.CountsOf(vehicle);
                Assert.That((counts.BumpsTaken, counts.BumpsCaused, counts.Ejections), Is.EqualTo((0, 0, 0)));
            }
        }

        [Test]
        public void Laps_and_Checkpoints_go_on_from_the_place_of_the_other_also_in_another_lap()
        {
            var lap = track.CentreLine.Count;
            Pass(ahead, 0, lap + 40);
            Pass(user, 0, 20);
            Settle((user, 20f, -2f), (ahead, 40f, 2f));
            var (passedByUser, passedByOther) = (Passed(user), Passed(ahead));
            Assert.That(passedByOther, Is.GreaterThan(passedByUser + track.Checkpoints.Count - 1), "is a lap ahead");
            Swap();
            Assert.That((Passed(user), Passed(ahead)), Is.EqualTo((passedByOther, passedByUser)), "and nothing in between counts");

            Pass(user, 40, lap + 5);
            Pass(ahead, 20, lap + 5);
            Assert.That((LapOf(user), LapOf(ahead)), Is.EqualTo((3, 2)));
            Assert.That(race.ProgressOf(user).HasMissedCheckpoint || race.ProgressOf(ahead).HasMissedCheckpoint, Is.False);
        }

        [Test]
        public void Whoever_is_swapped_to_where_a_Checkpoint_was_missed_has_to_go_back()
        {
            Pass(user, 0, 20);
            var missed = track.PointOf(5);
            // Across the grass, past too many of them.
            Jump(user, missed - 5);
            Pass(user, missed - 5, missed + 5);
            Assert.That(race.ProgressOf(user).HasMissedCheckpoint, Is.True);
            Pass(ahead, 0, missed + 20);
            Settle((user, missed + 5f, -2f), (ahead, missed + 20f, 2f));
            Swap();
            Assert.That((race.ProgressOf(user).HasMissedCheckpoint, race.ProgressOf(ahead).HasMissedCheckpoint), Is.EqualTo((false, true)));
            Pass(user, missed + 20, track.CentreLine.Count + 5);
            Assert.That(LapOf(user), Is.EqualTo(2));
            Pass(ahead, missed + 5, track.CentreLine.Count + 5);
            Assert.That(LapOf(ahead), Is.EqualTo(1), "has not driven what is missing");
        }

        [Test]
        public void Just_before_the_line_the_lap_and_the_finish_belong_to_whoever_drives_over_it([Values(false, true)] bool isLastLap)
        {
            var lap = track.CentreLine.Count;
            var laps = isLastLap ? race.Laps : 1;
            Pass(ahead, 0, laps * lap - 1);
            Pass(user, 0, laps * lap - 12);
            Settle((user, lap - 12f, -2f), (ahead, lap - 1.5f, 2f));
            foreach (var vehicle in new[] { user, ahead }) Move(vehicle, 15f, turnedBy: 0f);
            Swap();
            Assert.That((LapOf(user), LapOf(ahead)), Is.EqualTo((laps, laps)));
            for (var i = 0; i < 12; i++) Step((user, FullThrottle), (ahead, FullThrottle));
            Assert.That(Passed(user), Is.EqualTo(laps * track.Checkpoints.Count + 1));
            Assert.That(Passed(ahead), Is.EqualTo(laps * track.Checkpoints.Count));
            Assert.That(race.ProgressOf(user).HasFinished, Is.EqualTo(isLastLap));
            Assert.That(race.ProgressOf(ahead).HasFinished, Is.False);
        }

        [Test]
        public void It_swaps_with_the_one_right_ahead_in_the_Race_and_not_with_the_nearest()
        {
            var (first, last) = (TestScene.Join(), TestScene.Join());
            Pass(last, 0, 20);
            Pass(user, 0, 25);
            Pass(ahead, 0, 50);
            Pass(first, 0, 55);
            Settle((last, 20f, 0f), (user, 25f, 0f), (ahead, 50f, 0f), (first, 55f, 0f));
            Swap();
            Assert.That(race.Standings, Is.EqualTo(new[] { first, user, ahead, last }));
        }

        [Test]
        public void It_is_kept_until_it_is_possible([Values] Hindrance hindrance)
        {
            Pass(user, 0, 30);
            Pass(ahead, 0, hindrance == Hindrance.IsBehind ? 20 : 50);
            Settle((user, 30f, -2f), (ahead, hindrance == Hindrance.IsBehind ? 20f : hindrance == Hindrance.IsTooFarAway ? 72f : 50f, 2f));
            if (hindrance == Hindrance.HasShield) ahead.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 1f });
            if (hindrance == Hindrance.HasNoDriver) ahead.GetComponent<Ejection>().TryBegin(new Impact(0f, 30f));
            if (hindrance == Hindrance.OtherIsInTheAir) Lift(ahead);
            if (hindrance == Hindrance.IsInTheAir) Lift(user);
            if (hindrance == Hindrance.HasFinished) race.Accept(ahead, new RaceProgress { CheckpointsPassed = 99, FinishPosition = 1 }, 1);
            var places = (user.transform.position, ahead.transform.position);
            Try();
            Assert.That(Carried(user), Is.EqualTo(PowerUp.Swap));
            Assert.That(Vector3.Distance(user.transform.position, places.Item1), Is.LessThan(1f));
            Assert.That(Vector3.Distance(ahead.transform.position, places.Item2), Is.LessThan(1f));

            if (hindrance == Hindrance.HasFinished) return;
            if (hindrance == Hindrance.IsBehind) Pass(ahead, 20, 50);
            Wait(8f);
            Settle((user, 30f, -2f), (ahead, 50f, 2f));
            Swap();
        }

        [Test]
        public void Nobody_swaps_places_twice_at_once([Values] bool isThirdOneInFront)
        {
            var third = TestScene.JoinFromElsewhere(race);
            Pass(user, 0, 30);
            Pass(ahead, 0, 42);
            Pass(third, 0, isThirdOneInFront ? 54 : 18);
            Settle((user, 30f, 0f), (ahead, 42f, 0f), (third, isThirdOneInFront ? 54f : 18f, 0f));
            var all = new[] { user, ahead, third };
            // Two of them want to at the same time, and one of these is right behind the other.
            var willing = isThirdOneInFront ? new[] { user, ahead } : new[] { user, third };
            foreach (var one in willing) one.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            TestScene.Simulate(TestScene.DeltaTime, all.Select(one => (one, willing.Contains(one) ? UsePowerUp : default)).ToArray());
            race.Step(TestScene.DeltaTime);
            Assert.That(willing.Count(one => Carried(one) == PowerUp.Swap), Is.EqualTo(1), "one of them has to wait");
            Assert.That(all.Select(one => one.GetComponent<PowerUps>().State.Swaps), Is.EquivalentTo(new[] { 0, 1, 1 }));
        }

        public enum Hindrance { IsBehind, HasShield, HasNoDriver, OtherIsInTheAir, IsInTheAir, IsTooFarAway, HasFinished }

        [Test]
        public void A_giant_car_stands_on_the_ground_there_too([Values] bool isUserGiant)
        {
            Pass(user, 0, 30);
            Pass(ahead, 0, 50);
            Settle((user, 30f, 0f), (ahead, 50f, 0f));
            BecomeGiant(isUserGiant ? user : ahead);
            Swap();
            for (var i = 0; i < 60; i++)
            {
                Step((user, default), (ahead, default));
                foreach (var vehicle in new[] { user, ahead }) Assert.That(Mathf.Abs(vehicle.GetComponent<Rigidbody>().linearVelocity.y), Is.LessThan(1f), "neither falls down nor is thrown up");
            }
        }

        [Test]
        public void A_giant_car_does_not_get_to_where_it_has_no_room([Values] bool isUserGiant, [Values] bool isBesideVehicle)
        {
            Pass(user, 0, 30);
            Pass(ahead, 0, 50);
            Settle((user, 30f, 0f), (ahead, 50f, 0f));
            BecomeGiant(isUserGiant ? user : ahead);
            var small = isUserGiant ? ahead : user;
            // Another Vehicle is twice as wide.
            var beside = small.transform.TransformPoint(isBesideVehicle ? 2.4f : 1.9f, 0f, 0f);
            GameObject inTheWay;
            if (isBesideVehicle)
            {
                var third = TestScene.JoinFromElsewhere(race);
                TestScene.Place(third, beside, small.transform.eulerAngles.y);
                inTheWay = third.gameObject;
            }
            else
            {
                inTheWay = GameObject.CreatePrimitive(PrimitiveType.Cube);
                inTheWay.transform.SetPositionAndRotation(beside, small.transform.rotation);
                Physics.SyncTransforms();
            }
            Try();
            Assert.That(Carried(user), Is.EqualTo(PowerUp.Swap));

            if (isBesideVehicle) TestScene.Place(inTheWay.GetComponent<Vehicle>(), track.CentreLine[track.CentreLine.Count / 2] + Vector3.up * TestScene.RideHeight, 0f);
            else Object.DestroyImmediate(inTheWay);
            Swap();
        }

        [UnityTest]
        public IEnumerator It_is_in_the_crates_of_a_Race_but_not_in_those_of_a_Derby([Values("RaceCircuit", "Scrapyard")] string scene)
        {
            yield return TestScene.Load(scene);
            var vehicle = TestScene.Join();
            var powerUps = vehicle.GetComponent<PowerUps>();
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            Random.InitState(1);
            var found = new HashSet<PowerUp>();
            for (var i = 0; i < 150; i++)
            {
                for (var seconds = 0f; !crate.IsThere && seconds < 20f; seconds += TestScene.DeltaTime) crate.Step(TestScene.DeltaTime);
                crate.Step(TestScene.DeltaTime);
                powerUps.Accept(default);
                TestScene.Place(vehicle, crate.transform.position, heading: 0f);
                crate.Step(TestScene.DeltaTime);
                found.Add(powerUps.State.Carried);
            }
            var expected = System.Enum.GetValues(typeof(PowerUp)).Cast<PowerUp>().Where(kind => kind != PowerUp.None && (kind != PowerUp.Swap || scene == "RaceCircuit"));
            Assert.That(found, Is.EquivalentTo(expected));
        }

        /// <summary>Uses it, and expects it to happen.</summary>
        void Swap()
        {
            Try();
            Assert.That(Carried(user), Is.EqualTo(PowerUp.None), "is used");
            Assert.That(Vector3.Distance(user.transform.position, justBefore.ahead.Place), Is.LessThan(0.5f));
            Assert.That(Vector3.Distance(ahead.transform.position, justBefore.user.Place), Is.LessThan(0.5f));
        }

        void Try()
        {
            if (Carried(user) != PowerUp.Swap) user.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            // Has to be pressed anew.
            TestScene.Simulate(TestScene.DeltaTime, (user, default), (ahead, default));
            // Decided in the step after the one in which the button goes down.
            TestScene.Simulate(TestScene.DeltaTime, (user, UsePowerUp), (ahead, default));
            justBefore = (Motion.Of(user), Motion.Of(ahead));
            race.Step(TestScene.DeltaTime);
        }

        /// <summary>Drives along the road without physics, from one point of the centre line to another, which counts on after a lap.</summary>
        void Pass(Vehicle vehicle, int from, int to)
        {
            // The first one lies behind the start line.
            if (from == 0) from = -3;
            for (var point = from; point < to; point = Mathf.Min(to, point + 4)) Jump(vehicle, point);
            Jump(vehicle, to);
        }

        void Jump(Vehicle vehicle, int point)
        {
            var count = track.CentreLine.Count;
            TestScene.PlaceOnRoad(track, vehicle, (point + count) % count);
            race.Step(TestScene.DeltaTime);
        }

        /// <summary>Puts them there and waits until they stand still.</summary>
        void Settle(params (Vehicle vehicle, float metres, float beside)[] places)
        {
            foreach (var (vehicle, metres, beside) in places)
            {
                var pose = track.PoseAt(metres, beside);
                TestScene.Place(vehicle, pose.position + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y);
            }
            race.Step(TestScene.DeltaTime);
            TestScene.Simulate(0.5f, places.Select(place => (place.vehicle, new VehicleInput { Handbrake = true })).ToArray());
            race.Step(TestScene.DeltaTime);
        }

        static void Move(Vehicle vehicle, float speed, float turnedBy)
        {
            TestScene.Place(vehicle, vehicle.transform.position, vehicle.transform.eulerAngles.y + turnedBy);
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * speed;
        }

        static void Lift(Vehicle vehicle) => TestScene.Place(vehicle, vehicle.transform.position + Vector3.up * 2f, vehicle.transform.eulerAngles.y);

        void BecomeGiant(Vehicle vehicle)
        {
            vehicle.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfGiant = 3f });
            TestScene.Place(vehicle, vehicle.transform.position + Vector3.up * 0.45f, vehicle.transform.eulerAngles.y);
            var brake = new VehicleInput { Handbrake = true };
            TestScene.Simulate(0.5f, (user, brake), (ahead, brake));
        }

        void Step(params (Vehicle, VehicleInput)[] driven)
        {
            TestScene.Simulate(TestScene.DeltaTime, driven);
            race.Step(TestScene.DeltaTime);
        }

        void Wait(float seconds)
        {
            for (var i = 0; i < seconds / TestScene.DeltaTime; i++) Step((user, default), (ahead, default));
        }

        int Passed(Vehicle vehicle) => race.ProgressOf(vehicle).CheckpointsPassed;

        int LapOf(Vehicle vehicle) => race.ProgressOf(vehicle).LapOf(race.Configuration);

        static PowerUp Carried(Vehicle vehicle) => vehicle.GetComponent<PowerUps>().State.Carried;

        static void AssertIsAt(Vehicle vehicle, Motion expected)
        {
            var now = Motion.Of(vehicle);
            Assert.That(Vector3.Distance(now.Place, expected.Place), Is.LessThan(0.01f), "place");
            Assert.That(Quaternion.Angle(now.Turn, expected.Turn), Is.LessThan(0.1f), "direction");
            Assert.That(Vector3.Distance(now.Velocity, expected.Velocity), Is.LessThan(0.01f), "speed");
        }

        struct Motion
        {
            public Vector3 Place;
            public Quaternion Turn;
            public Vector3 Velocity;

            public static Motion Of(Vehicle vehicle) => new Motion
            {
                Place = vehicle.transform.position,
                Turn = vehicle.transform.rotation,
                Velocity = vehicle.GetComponent<Rigidbody>().linearVelocity
            };
        }
    }
}
