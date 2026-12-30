using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>The dust, the sparks, the shaking screen and the push of a Start Boost.</summary>
    public class EffectTests
    {
        Track track;
        Race race;
        Vehicle vehicle;

        static int Dust => Object.FindAnyObjectByType<WheelDust>().GetComponent<ParticleSystem>().particleCount;
        static int SparkCount => Object.FindAnyObjectByType<Sparks>().GetComponent<ParticleSystem>().particleCount;

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Wheels_raise_dust_on_loose_ground_only(
            [Values("RaceCircuit", "City", "Desert", "Beach", "Mountains", "Forest", "PirateHarbour")] string scene)
        {
            yield return Load(scene);
            yield return Roll(aside: 0f);
            Assert.That(Dust > 0, Is.EqualTo(track.IsUnpaved), "on the road");
            vehicle.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(2f);
            Assert.That(Dust, Is.Zero, "settles");
            yield return Roll(aside: track.RoadWidth / 2f + 3f);
            Assert.That(Dust > 0, Is.EqualTo(scene != "City"), "beside the road");
        }

        [UnityTest]
        public IEnumerator In_the_rain_wheels_raise_spray_instead_of_dust([Values("RaceCircuit", "Beach")] string scene, [Values(0f, 10f)] float aside)
        {
            yield return Load(scene);
            track.Weather = Weather.Rain;
            yield return Roll(aside);
            var raised = new ParticleSystem.Particle[Dust];
            Object.FindAnyObjectByType<WheelDust>().GetComponent<ParticleSystem>().GetParticles(raised);
            Assert.That(raised, Is.Not.Empty);
            Assert.That(raised.All(drop => drop.startColor.b >= drop.startColor.r), "is of water, and dust is yellowish");
        }

        [UnityTest]
        public IEnumerator Whoever_lands_after_a_flight_raises_dust_even_on_asphalt()
        {
            yield return Load("RaceCircuit");
            TestScene.PlaceOnRoad(track, vehicle, 50f);
            yield return Drive(0.5f);
            Assert.That(Dust, Is.Zero);
            TestScene.PlaceOnRoad(track, vehicle, 50f, height: 2f);
            yield return Drive(0.8f);
            Assert.That(Dust, Is.GreaterThan(10));
        }

        [UnityTest]
        public IEnumerator Sparks_fly_at_a_Bump_and_at_a_wall_that_is_hit_hard_but_not_at_a_touch()
        {
            yield return Load("RaceCircuit");
            var other = TestScene.Join();
            yield return Meet(other, speed: 3f);
            Assert.That(SparkCount, Is.Zero, "touched");
            yield return Meet(other, speed: 9f);
            Assert.That(SparkCount, Is.GreaterThan(5), "Bumped");
            yield return new WaitForSeconds(1f);

            TestScene.PlaceOnRoad(track, other, 200f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(8f, 4f, 1f);
            yield return Meet(wall.transform, speed: 4f);
            Assert.That(SparkCount, Is.Zero, "touched the wall");
            yield return Meet(wall.transform, speed: 12f);
            Assert.That(SparkCount, Is.GreaterThan(5), "hit the wall");
        }

        [UnityTest]
        public IEnumerator The_screen_shakes_at_a_Crash_of_a_Player_on_this_PC_and_calms_down([Values] bool isWanted)
        {
            new GameOptions { HasScreenShake = isWanted }.Save();
            yield return Load("RaceCircuit");
            var shake = Camera.main.GetComponent<CameraShake>();
            var other = TestScene.Join();
            yield return Meet(other, speed: 9f);
            Assert.That(shake.IsShaking, Is.False, "only a Bump");

            Crash(vehicle);
            yield return null;
            Assert.That(shake.IsShaking, Is.EqualTo(isWanted));
            for (var time = 0f; time < 1f; time += Time.deltaTime) yield return null;
            Assert.That(shake.IsShaking, Is.False, "once");
        }

        [UnityTest]
        public IEnumerator It_does_not_shake_at_the_Crash_of_somebody_else_unless_a_Player_here_has_hit_them()
        {
            yield return Load("RaceCircuit");
            var shake = Camera.main.GetComponent<CameraShake>();
            var other = TestScene.JoinFromElsewhere(race);
            TestScene.PlaceOnRoad(track, other, 200f);
            yield return Drive(0.2f);
            Crash(other);
            yield return null;
            Assert.That(shake.IsShaking, Is.False);
            other.GetComponent<Ejection>().CutShort();
            other.GetComponent<Ejection>().Step(EjectionRules.SecondsOfProtection);

            yield return Meet(other, speed: 9f);
            Crash(other);
            yield return null;
            Assert.That(vehicle.IsDriverless, Is.False);
            Assert.That(shake.IsShaking, Is.True);
        }

        [UnityTest]
        public IEnumerator In_the_Split_Screen_only_the_Half_of_whoever_has_crashed_shakes()
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return Load("RaceCircuit");
            var other = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, 50f);
            TestScene.PlaceOnRoad(track, other, 100f);
            yield return Drive(0.2f);
            Crash(other);
            yield return null;
            Assert.That(SplitScreen.ViewOf(other).Camera.GetComponent<CameraShake>().IsShaking, Is.True);
            Assert.That(SplitScreen.ViewOf(vehicle).Camera.GetComponent<CameraShake>().IsShaking, Is.False);
        }

        [UnityTest]
        public IEnumerator A_Start_Boost_lifts_the_front_wheels_for_a_moment()
        {
            yield return Load("RaceCircuit");
            yield return Drive(0.5f);
            Assert.That(RiseOfFrontWheels(), Is.EqualTo(0f).Within(0.05f));
            var headlights = vehicle.GetComponentInChildren<Light>(includeInactive: true).transform;
            var height = headlights.forward.y;

            // All that another PC hears of it from the Host.
            race.Accept(vehicle, new RaceProgress { SecondsLeftOfStartBoost = 1.2f }, 1);
            yield return Drive(0.3f);
            Assert.That(RiseOfFrontWheels(), Is.GreaterThan(0.4f));
            Assert.That(headlights.forward.y, Is.GreaterThan(height + 0.1f), "the headlights as well");
            Assert.That(vehicle.transform.up.y, Is.GreaterThan(0.999f), "only to look at");
            yield return Drive(0.8f);
            Assert.That(vehicle.IsBoosted, Is.True);
            Assert.That(RiseOfFrontWheels(), Is.EqualTo(0f).Within(0.05f), "over before the Start Boost is");
        }

        /// <summary>m above the rear ones.</summary>
        float RiseOfFrontWheels() => vehicle.transform.Find("Wheel Front Left").position.y - vehicle.transform.Find("Wheel Rear Left").position.y;

        IEnumerator Load(string scene)
        {
            yield return TestScene.Load(scene);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            TestScene.StartRace(race);
            Time.captureDeltaTime = TestScene.DeltaTime;
            yield return null;
        }

        static void Crash(Vehicle who) => Assert.That(who.GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);

        IEnumerator Roll(float aside)
        {
            var pose = track.PoseAt(track.Length * 0.1f, aside);
            var place = pose.position;
            if (aside != 0f) place.y = track.LandHeightAt(place);
            TestScene.Place(vehicle, place + Vector3.up * TestScene.RideHeight, pose.rotation.eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = pose.rotation * Vector3.forward * 12f;
            yield return Drive(0.4f);
        }

        /// <summary>Drives straight into something on the road.</summary>
        IEnumerator Meet(Component other, float speed)
        {
            var pose = track.PoseAt(50f, 0f);
            var (forward, place) = (pose.rotation * Vector3.forward, pose.position + Vector3.up * TestScene.RideHeight);
            var heading = pose.rotation.eulerAngles.y;
            if (other.TryGetComponent<Rigidbody>(out _)) TestScene.Place(other, place + forward * 6f, heading);
            else other.transform.SetPositionAndRotation(place + forward * 5f, pose.rotation);
            TestScene.Place(vehicle, place, heading);
            vehicle.GetComponent<Rigidbody>().linearVelocity = forward * speed;
            // Until they have only just met.
            yield return Drive(2.2f / speed + 0.1f);
        }

        IEnumerator Drive(float seconds)
        {
            for (var time = 0f; time < seconds; time += TestScene.DeltaTime)
            {
                foreach (var one in race.Standings) one.Step(default, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                yield return null;
            }
        }
    }
}
