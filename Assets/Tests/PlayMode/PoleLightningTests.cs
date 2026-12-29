using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The small flashes at the tip of the pole of a Bumper Car, which it has instead of exhaust fumes and flames.</summary>
    public class PoleLightningTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Race race;
        Vehicle vehicle;

        // How many flashes were seen, added up over all frames.
        int seen;
        float longest;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            race = Object.FindAnyObjectByType<Race>();
            vehicle = Join("Bumper Car");
            TestScene.StartRace(race);
            // It would decide about the fuel and the Start Boost again.
            race.enabled = false;
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            Time.captureDeltaTime = TestScene.DeltaTime;
            yield return Drive(0.5f);
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Some_flash_while_it_stands_more_when_it_accelerates_and_a_lot_with_a_Start_Boost()
        {
            yield return Drive(3f);
            var standing = seen;
            Assert.That(standing, Is.GreaterThan(0));
            yield return Drive(3f, FullThrottle);
            var accelerating = seen;
            Assert.That(accelerating, Is.GreaterThan(2 * standing));
            vehicle.IsBoosted = true;
            yield return Drive(3f, FullThrottle);
            Assert.That(seen, Is.GreaterThan(2 * accelerating));
        }

        [UnityTest]
        public IEnumerator A_Turbo_gives_a_lot_of_lightning_and_no_flames()
        {
            yield return Drive(1.5f, FullThrottle);
            var usual = seen;
            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            yield return Drive(0.1f, new VehicleInput { Throttle = 1f, UsePowerUp = true });
            yield return Drive(1.5f, FullThrottle);
            Assert.That(vehicle.GetComponent<PowerUps>().State.HasTurbo, Is.True);
            Assert.That(seen, Is.GreaterThan(2 * usual));
            Assert.That(vehicle.GetComponentsInChildren<Transform>().Select(part => part.name), Has.None.Contains("Flame"));
        }

        [UnityTest]
        public IEnumerator In_Limp_Mode_there_are_only_a_few_weak_ones()
        {
            yield return Drive(4f, FullThrottle);
            var (usual, usualLength) = (seen, longest);
            vehicle.IsLimping = true;
            yield return Drive(0.2f, FullThrottle);
            yield return Drive(4f, FullThrottle);
            Assert.That(seen, Is.InRange(1, usual / 4));
            Assert.That(longest, Is.LessThan(0.75f * usualLength));
        }

        [UnityTest]
        public IEnumerator There_is_a_burst_at_a_Bump_but_not_at_a_touch()
        {
            var other = Join("Mini");
            yield return Meet(other, speed: 3f);
            var touched = seen;
            yield return Meet(other, speed: 9f);
            Assert.That(seen, Is.GreaterThan(touched + 10));
        }

        [UnityTest]
        public IEnumerator It_stays_small_and_at_the_tip_of_the_pole()
        {
            vehicle.IsBoosted = true;
            yield return Drive(2f, FullThrottle);
            Assert.That(longest, Is.InRange(0.3f, 1.6f), "m");
        }

        [UnityTest]
        public IEnumerator It_has_no_exhaust_fumes_and_the_others_have_no_lightning()
        {
            var puffs = Object.FindAnyObjectByType<ExhaustFumes>().GetComponent<ParticleSystem>();
            yield return Drive(1.5f, FullThrottle);
            Assert.That(puffs.particleCount, Is.Zero);
            vehicle.Model = ModelNamed("Mini");
            yield return Drive(0.2f, FullThrottle);
            yield return Drive(1.5f, FullThrottle);
            Assert.That(puffs.particleCount, Is.GreaterThan(0));
            Assert.That(seen, Is.Zero);
        }

        static VehicleModel ModelNamed(string name) => AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{name}.asset");

        static Vehicle Join(string model)
        {
            var vehicle = TestScene.Join();
            vehicle.Model = ModelNamed(model);
            return vehicle;
        }

        /// <summary>Drives into the other one, and looks until just after that.</summary>
        IEnumerator Meet(Vehicle other, float speed)
        {
            var pose = race.Track.PoseAt(50f, 0f);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            TestScene.Place(other, pose.position + pose.forward * 5f + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y);
            yield return Drive(0.3f);
            vehicle.GetComponent<Rigidbody>().linearVelocity = pose.forward * speed;
            yield return Drive(0.6f);
        }

        IEnumerator Drive(float seconds, VehicleInput input = default)
        {
            seen = 0;
            longest = 0f;
            for (var time = 0f; time < seconds; time += Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, race.Standings.Select(each => (each, each == vehicle ? input : default)).ToArray());
                yield return null;
                // Rises with the bodywork at a Start Boost.
                var tip = vehicle.transform.Find("Look").TransformPoint(vehicle.Model.PoleTip);
                foreach (var flash in vehicle.GetComponentsInChildren<LineRenderer>().Where(line => line.enabled))
                {
                    seen++;
                    for (var i = 0; i < flash.positionCount; i++)
                        longest = Mathf.Max(longest, Vector3.Distance(tip, flash.transform.TransformPoint(flash.GetPosition(i))));
                }
            }
        }
    }
}
