using System.Collections;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What Vehicles do to the water of a puddle on the race circuit.</summary>
    public class PuddleSplashTests
    {
        Track track;
        Vehicle vehicle;
        ParticleSystem drops;
        PuddleSurfaces surfaces;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            vehicle = TestScene.Join();
            drops = track.GetComponentInChildren<ParticleSystem>();
            surfaces = track.GetComponent<PuddleSurfaces>();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            Time.captureDeltaTime = TestScene.DeltaTime;
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Slow_Vehicles_only_make_waves()
        {
            var seen = new Seen();
            yield return Cross(3f, track.Puddles[0].beside, 0f, seen);
            Assert.That(seen.Waves, Is.GreaterThan(3));
            Assert.That(seen.Drops, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Fast_Vehicles_throw_up_much_more_water_than_those_at_half_the_speed()
        {
            var (half, fast) = (new Seen(), new Seen());
            yield return Cross(10f, track.Puddles[0].beside, 0f, half);
            yield return new WaitForSeconds(3.5f);
            Assert.That(drops.particleCount + surfaces.WaveCount, Is.Zero, "calm again");
            yield return Cross(20f, track.Puddles[0].beside, 0f, fast);

            TestContext.WriteLine($"{half.Drops} and {fast.Drops} drops at the same time");
            Assert.That(half.Drops, Is.GreaterThan(20));
            Assert.That(fast.Drops, Is.GreaterThan(2 * half.Drops));
            Assert.That(fast.Waves, Is.GreaterThan(3));
        }

        [UnityTest]
        public IEnumerator Nothing_splashes_beside_a_puddle_or_when_flying_across_it()
        {
            var (beside, above) = (new Seen(), new Seen());
            yield return Cross(20f, -track.Puddles[0].beside + 1f, 0f, beside);
            yield return Cross(20f, track.Puddles[0].beside, 1.8f, above);
            Assert.That(beside.Drops + beside.Waves, Is.Zero, "beside it");
            Assert.That(above.Drops + above.Waves, Is.Zero, "above it");
        }

        /// <param name="height">m above the road.</param>
        IEnumerator Cross(float speed, float beside, float height, Seen seen)
        {
            var puddle = track.Puddles[0];
            var start = track.PoseAt(puddle.metres - puddle.length / 2f - 3f, beside);
            var forward = start.rotation * Vector3.forward;
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.Place(vehicle, start.position + Vector3.up * (0.72f + height), start.rotation.eulerAngles.y);
            var metres = puddle.length + 6f;
            for (var passed = 0f; passed < metres; passed = Vector3.Dot(body.position - start.position, forward))
            {
                body.linearVelocity = forward * speed + Vector3.up * (height > 0f ? 0f : body.linearVelocity.y);
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, default));
                yield return null;
                seen.Drops = Mathf.Max(seen.Drops, drops.particleCount);
                seen.Waves = Mathf.Max(seen.Waves, surfaces.WaveCount);
            }
        }

        /// <summary>The most at the same time.</summary>
        sealed class Seen
        {
            public int Drops;
            public int Waves;
        }
    }
}
