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
    /// <summary>What the rain changes on every Track.</summary>
    [TestFixture("RaceCircuit"), TestFixture("City"), TestFixture("Desert"), TestFixture("Beach"), TestFixture("Mountains"), TestFixture("Forest"), TestFixture("PirateHarbour")]
    public class RainTests
    {
        // m. Vehicles fly farther the faster they are, with a Turbo even farther than usual.
        const float FarthestFlight = 40f;

        readonly string scene;
        Track track;

        public RainTests(string scene) => this.scene = scene;

        [UnitySetUp]
        public IEnumerator LoadTrack()
        {
            yield return TestScene.Load(scene);
            track = Object.FindAnyObjectByType<Track>();
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
            TestSetup.Reset();
        }

        [Test]
        public void Vehicles_slide_farther_in_the_rain_but_do_not_lose_all_their_grip()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(Object.FindAnyObjectByType<Race>());
            var dry = SlowedDown(vehicle);
            track.Weather = Weather.Rain;
            var wet = SlowedDown(vehicle);

            TestContext.WriteLine($"{wet:F1} m/s instead of {dry:F1} m/s");
            Assert.That(wet / dry, Is.InRange(0.6f, 0.87f));
        }

        [Test]
        public void Rain_leaves_a_few_more_Puddles_and_the_sun_dries_them()
        {
            var before = track.Puddles.ToArray();
            track.Weather = Weather.Rain;
            Assert.That(track.Puddles.Count, Is.InRange(before.Length + 3, before.Length + 5));
            Assert.That(before, Is.SubsetOf(track.Puddles));
            var added = track.Puddles.Except(before).First();
            var place = track.PoseAt(added.metres, added.beside).position;
            Assert.That(track.IsWet(place), Is.True);
            track.Weather = Weather.Sun;
            Assert.That(track.IsWet(place), Is.False);
            Assert.That(track.Puddles, Is.EqualTo(before));
        }

        [Test]
        public void No_Puddle_is_where_Vehicles_start_land_or_stay_dry()
        {
            track.Weather = Weather.Rain;
            foreach (var puddle in track.Puddles)
            {
                var (from, to) = (puddle.metres - puddle.length / 2f, puddle.metres + puddle.length / 2f);
                var where = $"at {puddle.metres} m";
                Assert.That(track.RoadWidth / 2f + Mathf.Abs(puddle.beside) - puddle.width / 2f, Is.GreaterThan(2.5f), $"room to drive past {where}");
                Assert.That(from > 15f && to < track.Length - 30f, $"start and finish {where}");
                foreach (var jump in track.Jumps) Assert.That(to < jump.stretch.from || from > jump.Lip + FarthestFlight, $"Jump {where}");
                for (var point = Mathf.FloorToInt(from); point <= to; point++)
                {
                    Assert.That(track.IsCovered(point), Is.False, $"Roof {where}");
                    Assert.That(track.IsPlanked(point), Is.False, $"planks {where}");
                }
                foreach (var other in track.Puddles.Where(other => other.metres > puddle.metres))
                    Assert.That(other.metres - other.length / 2f, Is.GreaterThan(to + 5f), $"the next one {where}");
            }
        }

        [UnityTest]
        public IEnumerator Rain_is_seen_and_heard_only_when_it_rains()
        {
            var sun = Object.FindObjectsByType<Light>().Single(light => light.type == LightType.Directional);
            var look = Object.FindAnyObjectByType<WeatherLook>();
            var usual = sun.intensity;
            yield return null;
            AssertRaining(false);

            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions { Weather = WeatherChoice.Rain });
            yield return LoadTrack();
            yield return null;
            Assert.That(track.Weather, Is.EqualTo(Weather.Rain), "as it was set in the menu");
            sun = Object.FindObjectsByType<Light>().Single(light => light.type == LightType.Directional);
            look = Object.FindAnyObjectByType<WeatherLook>();
            AssertRaining(true);

            track.Weather = Weather.Sun;
            AssertRaining(false);

            void AssertRaining(bool isRaining)
            {
                Assert.That(look.IsRaining, Is.EqualTo(isRaining));
                Assert.That(look.GetComponent<AudioSource>().isPlaying, Is.EqualTo(isRaining));
                Assert.That(sun.intensity, isRaining ? Is.LessThan(usual) : Is.EqualTo(usual));
            }
        }

        [UnityTest]
        public IEnumerator Bots_finish_a_Race_in_the_rain([Values] BotLevel level)
        {
            TestScene.RestorePhysics();
            yield return BotsOnEveryTrackTests.LetBotsRace(scene, (BotChoice)level, WeatherChoice.Rain);
        }

        /// <returns>m/s that a push to the side has lost after a moment on a dry spot.</returns>
        float SlowedDown(Vehicle vehicle)
        {
            const float Push = 6f;
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.PlaceOnRoad(track, vehicle, 15f);
            TestScene.Simulate(1f, (vehicle, default));
            var right = vehicle.transform.right;
            body.linearVelocity = right * Push;
            TestScene.Simulate(0.1f, (vehicle, default));
            return Push - Vector3.Dot(body.linearVelocity, right);
        }
    }
}
