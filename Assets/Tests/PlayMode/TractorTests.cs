using System.Collections;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The chimney of the tractor, which puffs instead of two exhausts at the rear.</summary>
    public class TractorTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Vehicle vehicle;
        ParticleSystem puffs;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            var race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            vehicle.Model = TestScene.ModelNamed("Tractor");
            puffs = Object.FindAnyObjectByType<ExhaustFumes>().GetComponent<ParticleSystem>();
            TestScene.StartRace(race);
            // It would decide about the fuel again.
            race.enabled = false;
            TestScene.PlaceOnRoad(race.Track, vehicle, 20f);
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
        public IEnumerator Puffs_rise_from_the_tip_of_its_chimney_which_stands_beside_the_bonnet()
        {
            yield return Drive(2f);
            var chimney = Top("Chrome");
            var places = Puffs().Select(puff => vehicle.transform.InverseTransformPoint(puff.position)).ToArray();
            Assert.That(places, Is.Not.Empty);
            foreach (var place in places)
            {
                Assert.That(place.y, Is.GreaterThan(chimney.y - 0.1f));
                Assert.That(Vector2.Distance(new Vector2(place.x, place.z), new Vector2(chimney.x, chimney.z)), Is.LessThan(1.2f), "while it stands");
            }
        }

        [UnityTest]
        public IEnumerator It_puffs_faster_when_it_accelerates_and_not_at_all_without_fuel()
        {
            var idle = 0;
            yield return Count(3f, default, count => idle = count);
            Assert.That(idle, Is.InRange(6, 15), "single puffs");
            var accelerating = 0;
            yield return Count(3f, FullThrottle, count => accelerating = count);
            Assert.That(accelerating, Is.GreaterThan(2 * idle));
            vehicle.IsLimping = true;
            var limping = 0;
            yield return Count(1f, FullThrottle, count => limping = count);
            Assert.That(limping, Is.Zero);
        }

        /// <summary>How many new puffs there are in this time.</summary>
        IEnumerator Count(float seconds, VehicleInput input, System.Action<int> tell)
        {
            var count = 0;
            for (var time = 0f; time < seconds; time += Time.captureDeltaTime)
            {
                yield return Drive(Time.captureDeltaTime, input);
                count += Puffs().Count(puff => puff.startLifetime - puff.remainingLifetime < Time.captureDeltaTime * 0.99f);
            }
            tell(count);
        }

        ParticleSystem.Particle[] Puffs()
        {
            var all = new ParticleSystem.Particle[puffs.particleCount];
            puffs.GetParticles(all);
            return all;
        }

        /// <summary>The middle of the highest 10 cm of a part, in local space.</summary>
        Vector3 Top(string part)
        {
            var corners = vehicle.transform.Find($"Look/{part}").GetComponent<MeshFilter>().sharedMesh.vertices;
            var height = corners.Max(corner => corner.y);
            var highest = corners.Where(corner => corner.y > height - 0.1f).ToArray();
            return new Vector3(highest.Average(corner => corner.x), height, highest.Average(corner => corner.z));
        }

        IEnumerator Drive(float seconds, VehicleInput input = default)
        {
            for (var time = 0f; time < seconds - 0.001f; time += Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, (vehicle, input));
                yield return null;
            }
        }
    }
}
