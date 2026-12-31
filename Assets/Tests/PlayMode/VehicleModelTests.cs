using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Compares how the Vehicles that can be chosen handle, faster than real time.</summary>
    public class VehicleModelTests
    {
        const string Buggy = "Buggy";
        const string Mini = "Mini";
        const string Pickup = "Pickup";
        const string SportsCar = "Sports Car";
        const string BumperCar = "Bumper Car";
        const string Tractor = "Tractor";
        const string IceCreamVan = "Ice Cream Van";
        const string FireEngine = "Fire Engine";

        VehicleModels models;

        [SetUp]
        public void FindModels() => models = AssetDatabase.LoadAssetAtPath<VehicleModels>("Assets/Vehicles/Vehicle Models.asset");

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void There_are_all_that_the_tests_know() =>
            Assert.That(models.All.Select(model => model.name), Is.EqualTo(TestScene.VehicleModels));

        [UnityTest]
        public IEnumerator The_tractor_is_the_fastest_on_rough_ground_the_buggy_comes_next_and_the_Bumper_Car_is_the_slowest()
        {
            yield return TestScene.Load("RaceCircuit");
            var track = Object.FindAnyObjectByType<Track>();
            var vehicle = TestScene.Join();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            var beside = Meadow(track);

            var speeds = Measure(model =>
            {
                Prepare(vehicle, model, beside, heading: 0f);
                TestScene.Simulate(1.6f, (vehicle, new VehicleInput { Throttle = 1f }));
                Assert.That(track.IsBesideRoad(vehicle.transform.position), Is.True);
                return vehicle.ForwardSpeed;
            });
            AssertIsAhead(speeds, Tractor, by: 1.05f);
            speeds.Remove(Tractor);
            AssertIsAhead(speeds, Buggy, by: 1.3f);
            foreach (var other in speeds.Keys.Where(other => other != BumperCar))
                Assert.That(speeds[BumperCar], Is.LessThan(speeds[other] / 1.1f), $"against {other}");
        }

        [UnityTest]
        public IEnumerator The_Bumper_Car_turns_in_the_fastest_the_ice_cream_van_comes_next_and_then_the_mini()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();

            var turned = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround, heading: 0f);
                TestScene.Simulate(0.7f, (vehicle, new VehicleInput { Throttle = 1f }));
                TestScene.Simulate(0.15f, (vehicle, new VehicleInput { Throttle = 1f, Steer = 1f }));
                return vehicle.transform.eulerAngles.y;
            });
            AssertIsAhead(turned, BumperCar, by: 1.1f);
            turned.Remove(BumperCar);
            AssertIsAhead(turned, IceCreamVan, by: 1.1f);
            turned.Remove(IceCreamVan);
            AssertIsAhead(turned, Mini, by: 1.1f);
        }

        [UnityTest]
        public IEnumerator The_fire_engine_is_the_heaviest_and_turns_in_the_slowest()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();
            foreach (var other in models.All.Where(model => model.name != FireEngine))
                Assert.That(TestScene.ModelNamed(FireEngine).Stats.weight, Is.GreaterThan(1.1f * other.Stats.weight), other.name);

            var turned = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround, heading: 0f);
                TestScene.Simulate(0.7f, (vehicle, new VehicleInput { Throttle = 1f }));
                TestScene.Simulate(0.15f, (vehicle, new VehicleInput { Throttle = 1f, Steer = 1f }));
                return vehicle.transform.eulerAngles.y;
            });
            foreach (var other in turned.Keys.Where(other => other != FireEngine))
                Assert.That(turned[FireEngine], Is.LessThan(turned[other] / 1.1f), $"against {other}");
        }

        [UnityTest]
        public IEnumerator The_Bumper_Car_needs_the_least_room_to_turn_around()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();

            var room = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround, heading: 0f);
                TestScene.Simulate(1.2f, (vehicle, new VehicleInput { Throttle = 1f }));
                var start = vehicle.transform.position.z;
                while (vehicle.GetComponent<Rigidbody>().linearVelocity.z > 0f) TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = 1f, Steer = 1f }));
                return vehicle.transform.position.z - start;
            });
            foreach (var other in room.Keys.Where(other => other != BumperCar))
                Assert.That(room[BumperCar], Is.LessThan(room[other] / 1.1f), $"against {other}");
        }

        [UnityTest]
        public IEnumerator The_fire_engine_Bumps_the_hardest_the_pickup_comes_next_and_the_Bumper_Car_harder_than_the_mini_and_the_buggy()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();
            var bumped = Object.Instantiate(vehicle);

            var pushed = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround + Vector3.back * 9f, heading: 0f);
                TestScene.Place(bumped, TestScene.OpenGround, heading: 90f);
                TestScene.Simulate(1.2f, (vehicle, new VehicleInput { Throttle = 1f }), (bumped, default));
                return bumped.transform.position.z - TestScene.OpenGround.z;
            });
            AssertIsAhead(pushed, FireEngine, by: 1.1f);
            pushed.Remove(FireEngine);
            AssertIsAhead(pushed, Pickup, by: 1.15f);
            foreach (var other in new[] { Mini, Buggy }) Assert.That(pushed[BumperCar], Is.GreaterThan(pushed[other] * 1.15f), $"against {other}");
        }

        [UnityTest]
        public IEnumerator The_fire_engine_the_pickup_and_the_tractor_are_harder_to_push_aside_than_the_light_ones_and_the_ice_cream_van_is_the_easiest()
        {
            yield return TestScene.Load();
            var bumped = TestScene.FindVehicle();
            var vehicle = Object.Instantiate(bumped);
            vehicle.Model = models.All.Single(model => model.name == Buggy);

            var pushed = Measure(model =>
            {
                Prepare(bumped, model, TestScene.OpenGround, heading: 90f);
                TestScene.Place(vehicle, TestScene.OpenGround + Vector3.back * 9f, heading: 0f);
                TestScene.Simulate(1.2f, (vehicle, new VehicleInput { Throttle = 1f }), (bumped, default));
                return bumped.transform.position.z - TestScene.OpenGround.z;
            });
            foreach (var heavy in new[] { FireEngine, Pickup, Tractor })
                foreach (var other in new[] { Mini, Buggy, SportsCar, IceCreamVan })
                    Assert.That(pushed[heavy], Is.LessThan(pushed[other] / 1.15f), $"{heavy} against {other}");
            AssertIsAhead(pushed, IceCreamVan, by: 1.15f);
        }

        [UnityTest]
        public IEnumerator The_tractor_accelerates_the_slowest()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();

            var speeds = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround, heading: 90f);
                TestScene.Simulate(1f, (vehicle, new VehicleInput { Throttle = 1f }));
                return vehicle.ForwardSpeed;
            });
            foreach (var other in speeds.Keys.Where(other => other != Tractor))
                Assert.That(speeds[Tractor], Is.LessThan(speeds[other] / 1.03f), $"against {other}");
        }

        [UnityTest]
        public IEnumerator The_sports_car_is_the_fastest_on_a_straight_then_the_fire_engine_and_the_Bumper_Car_the_slowest_with_the_tractor_a_little_ahead()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();

            var speeds = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround, heading: 90f);
                TestScene.Simulate(1.8f, (vehicle, new VehicleInput { Throttle = 1f }));
                return vehicle.ForwardSpeed;
            });
            AssertIsAhead(speeds, SportsCar, by: 1.05f);
            Assert.That(speeds.OrderByDescending(entry => entry.Value).Select(entry => entry.Key).ElementAt(1), Is.EqualTo(FireEngine));
            Assert.That(speeds.OrderBy(entry => entry.Value).Select(entry => entry.Key).Take(2), Is.EqualTo(new[] { BumperCar, Tractor }));
            Assert.That(speeds[Tractor] / speeds[BumperCar], Is.InRange(1.01f, 1.05f));
        }

        [UnityTest]
        public IEnumerator The_sports_car_slides_the_furthest_in_a_corner_and_the_ice_cream_van_comes_next()
        {
            yield return TestScene.Load();
            var vehicle = TestScene.FindVehicle();

            var slid = Measure(model =>
            {
                Prepare(vehicle, model, TestScene.OpenGround, heading: 90f);
                TestScene.Simulate(0.9f, (vehicle, new VehicleInput { Throttle = 1f }));
                TestScene.Simulate(0.8f, (vehicle, new VehicleInput { Throttle = 0.7f, Steer = 1f }));
                return Vector3.Angle(vehicle.transform.forward, vehicle.GetComponent<Rigidbody>().linearVelocity);
            });
            AssertIsAhead(slid, SportsCar, by: 1.05f);
            var others = slid.Where(each => each.Key != SportsCar).ToDictionary(each => each.Key, each => each.Value);
            AssertIsAhead(others, IceCreamVan, by: 1.1f);
            slid.Remove(IceCreamVan);
            AssertIsAhead(slid, SportsCar, by: 1.15f);
        }

        [UnityTest]
        public IEnumerator None_is_clearly_the_fastest_around_the_Track()
        {
            var seconds = new float[models.All.Count];
            for (var i = 0; i < seconds.Length; i++)
            {
                yield return TestScene.Load("RaceCircuit");
                TestScene.LeaveOutPowerUpCrates();
                var race = Object.FindAnyObjectByType<Race>();
                var vehicle = TestScene.Join();
                vehicle.Model = models.All[i];
                TestScene.StartRace(race);
                var bot = new Bot(vehicle, Object.FindAnyObjectByType<Track>(), BotLevel.Hard, seed: 1);
                while (race.ProgressOf(vehicle).CheckpointsPassed <= 2 * race.Configuration.Checkpoints && seconds[i] < 120f)
                {
                    seconds[i] += TestScene.DeltaTime;
                    TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
                    race.Step(TestScene.DeltaTime);
                }
                TestContext.WriteLine($"{models.All[i].name}: {seconds[i]:F1} s for two laps");
            }

            Assert.That(seconds.Max() / seconds.Min(), Is.LessThan(1.04f));
        }

        /// <summary>By the names of the Vehicle Models.</summary>
        Dictionary<string, float> Measure(System.Func<VehicleModel, float> measure)
        {
            var measured = models.All.ToDictionary(model => model.name, measure);
            TestContext.WriteLine(string.Join(", ", measured.Select(entry => $"{entry.Key} {entry.Value:F2}")));
            return measured;
        }

        /// <summary>One is ahead of all others in something, by at least this factor.</summary>
        static void AssertIsAhead(Dictionary<string, float> measured, string name, float by)
        {
            foreach (var other in measured.Keys.Where(other => other != name))
                Assert.That(measured[name], Is.GreaterThan(measured[other] * by), $"{name} against {other}");
        }

        static void Prepare(Vehicle vehicle, VehicleModel model, Vector3 position, float heading)
        {
            vehicle.Model = model;
            TestScene.Place(vehicle, position, heading);
            TestScene.Simulate(0.3f, (vehicle, default));
        }

        /// <summary>A place on rough ground with some of it ahead to the north.</summary>
        static Vector3 Meadow(Track track)
        {
            for (var x = -80f; x <= 80f; x += 4f)
                for (var z = -80f; z <= 60f; z += 4f)
                {
                    var isFree = Enumerable.Range(0, 11).All(i => Physics.Raycast(new Vector3(x, 50f, z + i * 3f), Vector3.down, out var hit, 100f)
                        && Mathf.Abs(hit.normal.y) > 0.995f && hit.collider.TryGetComponent<TrackSurface>(out var ground) && ground.IsRoughAt(hit.point));
                    if (isFree && Physics.Raycast(new Vector3(x, 50f, z), Vector3.down, out var start)) return start.point + Vector3.up * 0.75f;
                }
            Assert.Fail("no meadow");
            return default;
        }
    }
}
