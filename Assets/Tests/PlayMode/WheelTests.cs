using System.Collections;
using System.Linq;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>How the wheels of the Vehicles stand, roll and steer.</summary>
    public class WheelTests
    {
        static readonly string[] Front = { "Wheel Front Left", "Wheel Front Right" };
        static readonly string[] Rear = { "Wheel Rear Left", "Wheel Rear Right" };

        Track track;
        Vehicle vehicle;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            var race = Object.FindAnyObjectByType<Race>();
            track = race.Track;
            vehicle = TestScene.Join();
            TestScene.StartRace(race);
            Time.captureDeltaTime = TestScene.DeltaTime;
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Every_wheel_stands_on_the_ground_and_rolls_as_far_as_the_Vehicle_drives([ValueSource(typeof(TestScene), nameof(TestScene.VehicleModels))] string model)
        {
            yield return Stand(model);
            foreach (var wheel in Front.Concat(Rear))
            {
                var place = Wheel(wheel).position;
                Assert.That(Physics.Raycast(place, Vector3.down, out var ground, 3f), Is.True);
                Assert.That(place.y - RadiusOf(wheel), Is.EqualTo(ground.point.y).Within(0.03f), wheel);
            }

            yield return Drive(0.5f, new VehicleInput { Throttle = 1f });
            var wheels = Front.Concat(Rear).ToArray();
            var rolled = new float[wheels.Length];
            var driven = 0f;
            for (var frame = 0; frame < 30; frame++)
            {
                var before = wheels.Select(wheel => Wheel(wheel).localRotation).ToArray();
                var from = vehicle.transform.position;
                yield return Drive(TestScene.DeltaTime, new VehicleInput { Throttle = 1f });
                driven += Vector3.Distance(from, vehicle.transform.position);
                for (var i = 0; i < wheels.Length; i++) rolled[i] += Quaternion.Angle(before[i], Wheel(wheels[i]).localRotation) * Mathf.Deg2Rad * RadiusOf(wheels[i]);
            }
            for (var i = 0; i < wheels.Length; i++) Assert.That(rolled[i], Is.EqualTo(driven).Within(5).Percent, wheels[i]);
        }

        [UnityTest]
        public IEnumerator The_rear_wheels_of_the_tractor_are_far_larger_than_the_front_ones_and_only_those_steer()
        {
            yield return Stand("Tractor");
            foreach (var wheel in Rear) Assert.That(RadiusOf(wheel), Is.GreaterThan(1.6f * RadiusOf(Front[0])));

            yield return Drive(0.5f, new VehicleInput { Steer = 1f });
            foreach (var wheel in Front) Assert.That(Vector3.SignedAngle(vehicle.transform.right, Wheel(wheel).right, vehicle.transform.up), Is.InRange(20f, 35f), wheel);
            foreach (var wheel in Rear) Assert.That(Vector3.Angle(vehicle.transform.right, Wheel(wheel).right), Is.LessThan(1f), wheel);
        }

        IEnumerator Stand(string model)
        {
            vehicle.Model = TestScene.ModelNamed(model);
            TestScene.PlaceOnRoad(track, vehicle, 20f);
            yield return Drive(0.7f, default);
        }

        IEnumerator Drive(float seconds, VehicleInput input)
        {
            for (var time = 0f; time < seconds - 0.001f; time += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, input));
                yield return null;
            }
        }

        Transform Wheel(string name) => vehicle.transform.Find(name);

        float RadiusOf(string wheel) => Wheel(wheel).Find("Tyre").GetComponent<MeshFilter>().sharedMesh.bounds.extents.y;
    }
}
