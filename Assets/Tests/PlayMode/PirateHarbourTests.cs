using System.Collections;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The pirate harbour with its ship, the cave, the cannons of the fort and the kraken.</summary>
    public class PirateHarbourTests
    {
        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadHarbour()
        {
            yield return TestScene.Load("PirateHarbour", withObstacles: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            GameObject.Find("Scenery").SetActive(false);
            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>()) obstacle.gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        Jump Ship => track.Jumps.Single();

        [Test]
        public void The_deck_of_the_ship_lies_high_above_the_Sea_and_the_road_drops_behind_it()
        {
            for (var metres = Ship.Lip - 13f; metres < Ship.Lip; metres++)
                Assert.That(HeightAt(metres) - track.WaterLevel, Is.InRange(3f, 4.2f), $"deck at {metres} m");
            Assert.That(HeightAt(Ship.Lip - 0.5f) - HeightAt(Ship.Lip + 3f), Is.GreaterThan(0.9f));
        }

        [Test]
        public void Every_Vehicle_Model_lands_safely_behind_the_ship([Values("Mini", "Buggy", "Pickup", "Sports Car", "Bumper Car")] string model, [Values] bool hasTurbo, [Values(-3.5f, 0f, 3.5f)] float beside)
        {
            LeaveOutObstacles();
            var vehicle = TestScene.Join();
            var from = track.PoseAt(Ship.stretch.from + 1f, beside);
            TestScene.Place(vehicle, from.position + Vector3.up * TestScene.RideHeight, from.rotation.eulerAngles.y);
            vehicle.Model = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset");
            TestScene.StartRace(race);
            var body = vehicle.GetComponent<Rigidbody>();
            body.linearVelocity = vehicle.transform.forward * vehicle.Stats.topSpeed;
            if (hasTurbo) vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            var autopilot = new Autopilot(vehicle, track.CentreLine);
            var (tilt, tookOff, lastInAir) = (0f, 0, 0);
            for (var step = 0; autopilot.Nearest < Ship.Lip + 10f || !vehicle.IsGrounded; step++)
            {
                Assert.That(step, Is.LessThan(10 * 60), $"stuck at {body.position}");
                var input = autopilot.Input();
                if (autopilot.Nearest < Ship.Lip) input = new VehicleInput { Throttle = 1f };
                input.UsePowerUp = step == 0;
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
                race.Step(TestScene.DeltaTime);
                tilt = Mathf.Max(tilt, Vector3.Angle(body.rotation * Vector3.up, Vector3.up));
                if (vehicle.IsGrounded) tookOff = lastInAir == 0 ? autopilot.Nearest : tookOff;
                else lastInAir = autopilot.Nearest;
            }
            TestContext.WriteLine($"leans up to {tilt:F0} degrees, in the air from {tookOff} to {lastInAir} m");
            Assert.That(tilt, Is.LessThan(40f));
            Assert.That(vehicle.IsDriverless, Is.False);
            Assert.That(track.IsBesideRoad(body.position + Vector3.down * 0.5f), Is.False, $"at {body.position}");
            Assert.That(lastInAir - tookOff, Is.GreaterThan(8), "m in the air");
        }

        [Test]
        public void Whoever_comes_slowly_gets_down_from_the_ship_and_back_up_again([Values] bool isGoingBack)
        {
            LeaveOutObstacles();
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, isGoingBack ? Ship.Lip + 12f : Ship.stretch.from - 3f, turnedBy: isGoingBack ? 180f : 0f);
            TestScene.StartRace(race);
            for (var step = 0; isGoingBack ? track.NearestPoint(vehicle.transform.position) > Ship.Lip - 5f : track.NearestPoint(vehicle.transform.position) < Ship.Lip + 15f; step++)
            {
                Assert.That(step, Is.LessThan(20 * 60), $"stuck at {vehicle.transform.position}");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = vehicle.ForwardSpeed < 8f ? 1f : 0f }));
            }
        }

        float HeightAt(float metres) => track.PoseAt(metres, 0f).position.y;

        static void LeaveOutObstacles()
        {
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
        }
    }
}
