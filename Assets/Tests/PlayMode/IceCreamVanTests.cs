using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The huge ice cream cone on the roof of the ice cream van.</summary>
    public class IceCreamVanTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Race race;
        Vehicle vehicle;

        // Of everything that was seen: how far the cone leans to the right and to the front, from -1 to 1.
        Vector2 least, most;
        float steepest;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            race = Object.FindAnyObjectByType<Race>();
            vehicle = Join("Ice Cream Van");
            TestScene.StartRace(race);
            race.enabled = false;
            TestScene.PlaceOnRoad(race.Track, vehicle, 20f);
            Time.captureDeltaTime = TestScene.DeltaTime;
            yield return Drive(5f);
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator The_cone_stands_upright_while_the_van_stands()
        {
            yield return Drive(1f);
            Assert.That(steepest, Is.LessThan(1f), "degrees");
        }

        [UnityTest]
        public IEnumerator It_leans_back_when_the_van_accelerates_and_to_the_front_when_it_brakes()
        {
            yield return Drive(0.4f, FullThrottle);
            Assert.That(least.y, Is.LessThan(-0.1f));
            Assert.That(most.y, Is.LessThan(0.01f));
            yield return Drive(1.2f, FullThrottle);
            yield return Drive(0.4f, new VehicleInput { Throttle = -1f });
            Assert.That(most.y, Is.GreaterThan(0.1f));
        }

        [UnityTest]
        public IEnumerator It_leans_out_of_a_corner([Values(-1f, 1f)] float steer)
        {
            yield return Drive(0.7f, FullThrottle);
            yield return Drive(0.6f, new VehicleInput { Throttle = 1f, Steer = steer });
            Assert.That(steer > 0f ? -least.x : most.x, Is.GreaterThan(0.1f));
        }

        [UnityTest]
        public IEnumerator It_swings_to_and_fro_after_a_Bump_but_never_falls_over_and_comes_to_rest_again()
        {
            var other = Join("Pickup");
            var pose = race.Track.PoseAt(20f, 0f);
            TestScene.Place(other, pose.position - pose.right * 5f + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y + 90f);
            yield return Drive(0.3f);
            other.GetComponent<Rigidbody>().linearVelocity = pose.right * 11f;
            yield return Drive(1.5f);
            Assert.That(least.x, Is.LessThan(-0.15f), "stays behind at first");
            Assert.That(most.x, Is.GreaterThan(0.1f), "and swings back");
            Assert.That(steepest, Is.LessThan(30f), "degrees");
            yield return Drive(4f);
            yield return Drive(0.5f);
            Assert.That(steepest, Is.LessThan(1.5f), "degrees");
        }

        [UnityTest]
        public IEnumerator It_collides_with_nothing_and_no_other_Vehicle_Model_has_one()
        {
            Assert.That(Cone.GetComponentsInChildren<Collider>(true), Is.Empty);
            foreach (var model in TestScene.VehicleModels)
            {
                vehicle.Model = TestScene.ModelNamed(model);
                yield return null;
                Assert.That(Cone.gameObject.activeInHierarchy, Is.EqualTo(model == "Ice Cream Van"), model);
            }
        }

        Transform Cone => vehicle.transform.Find("Look/Ice Cream Cone");

        static Vehicle Join(string model)
        {
            var vehicle = TestScene.Join();
            vehicle.Model = TestScene.ModelNamed(model);
            return vehicle;
        }

        IEnumerator Drive(float seconds, VehicleInput input = default)
        {
            (least, most, steepest) = (Vector2.positiveInfinity, Vector2.negativeInfinity, 0f);
            for (var time = 0f; time < seconds - 0.001f; time += Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, race.Standings.Select(each => (each, each == vehicle ? input : default)).ToArray());
                yield return null;
                var up = vehicle.transform.InverseTransformDirection(Cone.up);
                least = Vector2.Min(least, new Vector2(up.x, up.z));
                most = Vector2.Max(most, new Vector2(up.x, up.z));
                steepest = Mathf.Max(steepest, Vector3.Angle(up, Vector3.up));
            }
        }
    }
}
