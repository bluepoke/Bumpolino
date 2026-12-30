using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>How Bots drive a whole Derby among themselves, and how much happens in it.</summary>
    [TestFixture("Scrapyard"), TestFixture("BumperCarRink")]
    public class DerbyBotTests
    {
        const float Minutes = 3f;

        // For all eight together. It is up to 9 in the narrower Arena, and was 14 on average when they waited too long at the wall.
        const int MostResets = 12;

        // For all eight together while it swings 30 times. It is up to 12, and was about 30 when they did not look out for it.
        const int MostHitsByCrane = 20;

        readonly string scene;
        Derby derby;
        Arena arena;
        Bots bots;

        public DerbyBotTests(string scene) => this.scene = scene;

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Eight_Bots_hunt_each_other_for_a_whole_Derby_without_getting_stuck([Values] BotLevel level)
        {
            yield return Drive((BotChoice)level, blocks: 0);

            Assert.That(bumps + crashes, Is.GreaterThan(Minutes * 10f), "hunt each other");
            Assert.That(derby.Standings, Has.All.Matches<Vehicle>(vehicle => derby.ScoreOf(vehicle).Points > 0), "everybody hits somebody");
            Assert.That(crashesIntoObstacles, Is.LessThan(crashes), "Crashes are mostly on purpose");
            Assert.That(hitsByCrane, Is.LessThanOrEqualTo(MostHitsByCrane), "mostly avoid the crane");
            Assert.That(longestStop, Is.LessThan(15f), "nobody stays in one place");
            Assert.That(resets, Is.LessThanOrEqualTo(MostResets), "seldom stuck");
        }

        [UnityTest]
        public IEnumerator They_hunt_each_other_in_the_rain_too()
        {
            if (scene == "BumperCarRink") Assert.Ignore("It never rains there");
            yield return Drive(BotChoice.Medium, blocks: 0, Weather.Rain);

            Assert.That(bumps + crashes, Is.GreaterThan(Minutes * 10f), "hunt each other");
            Assert.That(longestStop, Is.LessThan(15f), "nobody stays in one place");
            Assert.That(resets, Is.LessThanOrEqualTo(MostResets), "seldom stuck");
        }

        [UnityTest]
        public IEnumerator They_drive_around_Obstacles()
        {
            if (scene == "Scrapyard") Assert.Ignore("It has enough of its own");
            yield return Drive(BotChoice.Hard, blocks: 5);

            Assert.That(bumps + crashes, Is.GreaterThan(Minutes * 10f), "hunt each other");
            Assert.That(crashesIntoObstacles, Is.LessThan(crashes), "mostly on purpose");
            Assert.That(longestStop, Is.LessThan(15f), "nobody stays in one place");
            Assert.That(resets, Is.LessThanOrEqualTo(MostResets), "seldom stuck");
        }

        [UnityTest]
        public IEnumerator A_Bot_turns_around_for_somebody_behind_it([Values(-1f, 1f)] float side)
        {
            yield return TestScene.Load(scene);
            TestScene.LeaveOutPowerUpCrates();
            derby = Object.FindAnyObjectByType<Derby>();
            arena = Object.FindAnyObjectByType<Arena>();
            var hunter = TestScene.Join();
            var standing = TestScene.Join();
            TestScene.StartRace(derby);
            TestScene.Place(standing, arena.Middle + new Vector3(side * 3f, TestScene.RideHeight, -9f), 90f);
            TestScene.Place(hunter, arena.Middle + Vector3.up * TestScene.RideHeight, 0f);
            var bot = derby.NewBot(hunter, BotLevel.Hard, 0);
            var seconds = 0f;
            for (; seconds < 10f && derby.ScoreOf(hunter).Points == 0; seconds += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, (hunter, bot.ReadInput()), (standing, default));
                derby.Step(TestScene.DeltaTime);
            }
            TestContext.WriteLine($"hits them after {seconds:F1} s");
            Assert.That(seconds, Is.LessThan(6f));
        }

        int bumps, crashes, crashesOfNobody, crashesIntoObstacles, hitsByCrane, resets;
        float longestStop;

        /// <summary>Lets eight Bots drive a whole Derby and notes what happens.</summary>
        /// <param name="blocks">How many fixed Obstacles stand around.</param>
        IEnumerator Drive(BotChoice choice, int blocks, Weather weather = Weather.Sun)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            derby = Object.FindAnyObjectByType<Derby>();
            arena = Object.FindAnyObjectByType<Arena>();
            bots = Object.FindAnyObjectByType<Bots>();
            arena.Weather = weather;
            Random.InitState(1);
            bots.Choice = choice;
            var block = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Concrete Block.prefab");
            for (var i = 0; i < blocks; i++) Object.Instantiate(block, arena.Middle + Quaternion.Euler(0f, 90f + i * 360f / blocks, 0f) * Vector3.forward * (0.28f * Mathf.Min(arena.Size.x, arena.Size.y)), Quaternion.identity);
            derby.LookForObstacles();
            bots.TakePlaces(Contest.StartPlaces);
            foreach (var vehicle in bots.Vehicles)
            {
                var counter = vehicle.GetComponent<BumpCounter>();
                Rigidbody lastHit = null;
                var hitByCraneAt = float.MinValue;
                counter.HitSomething += hit =>
                {
                    lastHit = hit.Other;
                    if (!lastHit || !lastHit.GetComponent<SwingingWreck>()) return;
                    // Whoever is pushed along by it touches it several times.
                    if (Time.time > hitByCraneAt + 2f && !vehicle.IsDriverless) hitsByCrane++;
                    hitByCraneAt = Time.time;
                };
                counter.Bumped += _ => bumps++;
                counter.Crashed += cause =>
                {
                    if (cause) crashes++;
                    // Into an Obstacle, or their own by ramming somebody.
                    else crashesOfNobody++;
                    if (lastHit && lastHit.GetComponent<Obstacle>()) crashesIntoObstacles++;
                };
            }

            // Steps are as long as ever, but many of them make up a frame.
            Time.captureDeltaTime = 0.1f;
            var places = new Dictionary<Vehicle, Vector3>();
            var movedAt = new Dictionary<Vehicle, (Vector3 place, float time)>();
            for (var giveUp = Time.time + 220f; derby.Clock.Phase != RacePhase.Over;)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                yield return null;
                foreach (var vehicle in bots.Vehicles)
                {
                    var place = vehicle.transform.position;
                    Assert.That(arena.RoomAt(place), Is.GreaterThan(0f), "stays inside");
                    // Farther than it can drive in that time.
                    if (places.TryGetValue(vehicle, out var last) && Vector3.Distance(last, place) > 4.9f) resets++;
                    places[vehicle] = place;
                    var isWaiting = !derby.Clock.IsRunning || vehicle.IsDriverless;
                    if (isWaiting || !movedAt.TryGetValue(vehicle, out var moved) || Vector3.Distance(moved.place, place) > 5f) movedAt[vehicle] = (place, Time.time);
                    else longestStop = Mathf.Max(longestStop, Time.time - moved.time);
                }
            }
            TestContext.WriteLine($"{scene}, {choice}, {blocks} blocks: {bumps / Minutes:F1} Bumps and {crashes / Minutes:F1} Crashes per minute, "
                + $"{crashesOfNobody} Crashes that nobody caused, {crashesIntoObstacles} of them into Obstacles, {hitsByCrane} hits by the crane, {resets} Resets, longest stop {longestStop:F0} s, points {string.Join(" ", derby.Standings.Select(vehicle => $"{derby.ScoreOf(vehicle).Points} ({vehicle.Model.name})"))}");
        }

        [SetUp]
        public void StartAfresh()
        {
            bumps = crashes = crashesOfNobody = crashesIntoObstacles = hitsByCrane = resets = 0;
            longestStop = 0f;
        }
    }
}
