using System.Collections;
using System.Collections.Generic;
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
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
            TestSetup.Reset();
        }

        Jump Ship => track.Jumps.Single();

        [Test]
        public void The_deck_of_the_ship_lies_high_above_the_Sea_and_the_road_drops_behind_it()
        {
            for (var metres = Ship.Lip - 13f; metres < Ship.Lip; metres++)
                Assert.That(HeightAt(metres) - track.WaterLevel, Is.InRange(3f, 4.2f), $"deck at {metres} m");
            Assert.That(HeightAt(Ship.Lip - 0.5f) - HeightAt(Ship.Lip + 3f), Is.GreaterThan(0.9f));
        }

        [Test]
        public void Every_Vehicle_Model_lands_safely_behind_the_ship([ValueSource(typeof(TestScene), nameof(TestScene.VehicleModels))] string model, [Values] bool hasTurbo, [Values(-3.5f, 0f, 3.5f)] float beside)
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

        static Fort Fort => Object.FindAnyObjectByType<Fort>();
        static Cannonball[] Balls => Object.FindObjectsByType<Cannonball>().OrderBy(ball => ball.Shot).ToArray();
        static KrakenArm Kraken => Object.FindAnyObjectByType<KrakenArm>();

        [Test]
        public void Every_cannonball_lands_on_the_road_in_a_fixed_rhythm_but_not_where_Vehicles_land()
        {
            Assert.That(Balls.Select(ball => ball.Shot), Is.EqualTo(Enumerable.Range(0, Fort.ShotCount)));
            Assert.That(Fort.ShotCount, Is.GreaterThanOrEqualTo(3));
            foreach (var ball in Balls)
            {
                var target = Fort.TargetOf(ball.Shot).position;
                var point = track.NearestPoint(target);
                Assert.That(Mathf.Abs(track.LaneOf(target, point)), Is.LessThan(track.RoadWidth / 2f - 1f));
                Assert.That(point < Ship.stretch.from || point > Ship.Lip + 40f, $"at {point} m");
                Assert.That(track.IsCovered(point), Is.False);
                var landings = Enumerable.Range(0, 3000).Select(step => step / 60d)
                    .Where(seconds => ball.PoseAt(seconds).position.y > target.y).ToArray();
                Assert.That(landings, Is.Not.Empty);
                Assert.That(landings.All(seconds => landings.Concat(new[] { double.NaN }).Any(other => seconds + Fort.SecondsOfRound > 50d || Mathf.Abs((float)(other - seconds - Fort.SecondsOfRound)) < 0.03f)), "over and over again");
                Assert.That(landings.Length / 60d, Is.LessThan(0.5d * 50d / Fort.SecondsOfRound), "is gone again soon");
                Assert.That(landings.Select(seconds => Vector3.Distance(Flat(ball.PoseAt(seconds).position), Flat(target))), Is.All.LessThan(2f));
            }
        }

        [UnityTest]
        public IEnumerator A_growing_shadow_shows_in_time_where_a_cannonball_lands()
        {
            TestScene.RestorePhysics();
            TestScene.Join();
            TestScene.StartRace(race);
            Time.captureDeltaTime = 0.05f;
            var marks = Object.FindObjectsByType<LandingMark>();
            var shown = Object.FindObjectsByType<CannonballLook>().OrderBy(ball => ball.Shot).ToArray();
            Assert.That(marks.Select(mark => mark.Shot), Is.EquivalentTo(Balls.Select(ball => ball.Shot)));
            var seen = marks.ToDictionary(mark => mark, _ => new List<float>());
            var landed = new HashSet<LandingMark>();
            for (var seconds = 0f; landed.Count < marks.Length; seconds += Time.deltaTime)
            {
                Assert.That(seconds, Is.LessThan(15f));
                yield return null;
                foreach (var mark in marks.Where(mark => !landed.Contains(mark)))
                {
                    var (ball, target) = (shown[mark.Shot], Fort.TargetOf(mark.Shot).position);
                    Assert.That(Vector3.Distance(mark.transform.position, target), Is.LessThan(0.2f));
                    if (mark.Near is { } near) seen[mark].Add(near);
                    if (!ball.GetComponent<Renderer>().enabled || Vector3.Distance(ball.transform.position, target) > 2.5f) continue;
                    landed.Add(mark);
                    Assert.That(seen[mark].Count * 0.05f, Is.GreaterThan(1.8f), "s before it lands");
                    Assert.That(seen[mark], Is.Ordered);
                    Assert.That(mark.GetComponent<Renderer>().enabled);
                }
            }
        }

        [UnityTest]
        public IEnumerator Every_shot_is_heard_when_it_is_fired_and_when_it_lands()
        {
            TestScene.RestorePhysics();
            TestScene.Join();
            TestScene.StartRace(race);
            Time.captureDeltaTime = 0.05f;
            // The start has been skipped.
            yield return null;
            var (fired, landed) = (new List<float>(), new List<float>());
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, _) =>
            {
                var sinceShots = Enumerable.Range(0, Fort.ShotCount).Select(shot => Fort.SecondsSinceShot(shot, race.SecondsSinceGreen));
                if (sound == Sound.FortCannon) fired.Add(sinceShots.Where(seconds => seconds >= 0f).Min());
                if (sound == Sound.CannonballImpact) landed.Add(sinceShots.Min(seconds => Mathf.Abs(seconds - Fort.SecondsOfFlight)));
            };
            for (var end = race.SecondsSinceGreen + Fort.SecondsOfRound; race.SecondsSinceGreen < end;) yield return null;

            foreach (var late in new[] { fired, landed })
            {
                Assert.That(late.Count, Is.EqualTo(Balls.Length).Within(1), "in one round");
                Assert.That(late, Is.All.LessThan(0.11f));
            }
        }

        [Test]
        public void The_kraken_swings_its_arm_across_the_road_in_a_fixed_rhythm_and_rests_beside_it()
        {
            var size = Kraken.GetComponent<BoxCollider>().size;
            var lanes = new List<float>();
            for (var seconds = 0f; seconds < Kraken.SecondsOfRound; seconds += 0.1f)
            {
                var pose = Kraken.PoseAt((double)seconds);
                Assert.That(Vector3.Distance(Kraken.PoseAt((double)seconds + 7 * Kraken.SecondsOfRound).position, pose.position), Is.LessThan(0.02f), "same rhythm");
                var point = track.NearestPoint(pose.position);
                var lane = Mathf.Abs(track.LaneOf(pose.position, point));
                lanes.Add(lane);
                if (lane < track.RoadWidth / 2f) Assert.That(pose.position.y - size.y / 2f - track.CentreLine[point].y, Is.InRange(0.05f, 0.65f), "just above the road");
            }
            Assert.That(lanes[0], Is.GreaterThan(track.RoadWidth / 2f + size.z / 2f), "rests beside the road");
            Assert.That(lanes.Min(), Is.LessThan(1f), "reaches the middle");
            var other = Kraken.PoseAt(-1f).position;
            Assert.That(Mathf.Abs(track.LaneOf(other, track.NearestPoint(other))), Is.GreaterThan(track.RoadWidth / 2f + size.z / 2f), "rests beside the road");
        }

        static IEnumerable<int> Shots => Enumerable.Range(0, 5);

        [Test]
        public void Whoever_stands_where_a_cannonball_lands_is_pushed_away([ValueSource(nameof(Shots))] int shot, [Values(0f, 45f, 90f, 135f)] float heading, [Values(-1f, 0f, 1f)] float beside)
        {
            var target = Fort.TargetOf(shot);
            StandInTheWay(target.position + target.rotation * new Vector3(beside, 0f, 0f), heading, 2.1f * Fort.SecondsOfRound, farthest: 30f);
        }

        [Test]
        public void Whoever_stands_in_the_way_of_the_kraken_is_pushed_away([Values(-0.6f, 0f, 0.6f)] float share, [Values(0f, 45f, 90f, 135f)] float heading) =>
            StandInTheWay(Kraken.PoseAt(share).position, heading, 2.1f * Kraken.SecondsOfRound, farthest: Vector3.Distance(Kraken.PoseAt(-1f).position, Kraken.PoseAt(1f).position));

        /// <summary>Two rounds, during which nobody drives away.</summary>
        void StandInTheWay(Vector3 place, float heading, float duration, float farthest)
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var point = track.NearestPoint(place);
            var start = track.PoseAt(point, track.LaneOf(place, point)).position;
            TestScene.Place(vehicle, start + Vector3.up * TestScene.RideHeight, heading);
            var (deepest, resets, last) = (0f, 0, vehicle.transform.position);
            for (var seconds = 0f; seconds < duration; seconds += TestScene.DeltaTime)
            {
                Step((vehicle, default));
                var now = vehicle.transform.position;
                if (Vector3.Distance(now, last) > 3f) resets++;
                last = now;
                deepest = Mathf.Min(deepest, now.y - (Ground.At(now)?.point.y ?? now.y));
            }
            var end = vehicle.transform.position;
            TestContext.WriteLine($"{Vector3.Distance(end, start):F1} m away, up to {-deepest:F2} m below the ground, {resets} Resets, at {end}");
            Assert.That(Vector3.Distance(end, start), Is.GreaterThan(1.5f));
            Assert.That(Vector3.Distance(end, start), Is.LessThan(farthest));
            Assert.That(deepest, Is.GreaterThan(-0.3f), "is not pressed into the ground");
            var touched = Physics.OverlapBox(end, new Vector3(1f, 0.3f, 1.7f), vehicle.transform.rotation).Where(shape => shape.GetComponentInParent<Obstacle>());
            Assert.That(touched, Is.Empty, "is free to drive on");
        }

        [Test]
        public void Driving_against_the_arm_of_the_kraken_is_a_Crash_that_nobody_has_caused()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var causes = new List<Vehicle>();
            vehicle.GetComponent<BumpCounter>().Crashed += causes.Add;
            while (Vector3.Distance(Kraken.transform.position, Kraken.PoseAt(0f).position) > 1f) Step();
            var (from, to) = (Flat(Kraken.PoseIn(0.4f).position), Flat(Kraken.PoseIn(0.8f).position));
            var against = (from - to).normalized;
            var start = from - against * 8f;
            TestScene.Place(vehicle, new Vector3(start.x, HeightAt(track.NearestPoint(start)) + TestScene.RideHeight, start.z), Quaternion.LookRotation(against).eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = against * 20f;
            for (var seconds = 0f; seconds < 1f; seconds += TestScene.DeltaTime) Step((vehicle, default));

            Assert.That(causes, Is.EqualTo(new Vehicle[] { null }));
        }

        [Test]
        public void A_direct_hit_by_a_cannonball_is_a_Crash_that_nobody_has_caused()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            var causes = new List<Vehicle>();
            vehicle.GetComponent<BumpCounter>().Crashed += causes.Add;
            var target = Fort.TargetOf(0);
            TestScene.Place(vehicle, target.position + Vector3.up * TestScene.RideHeight, target.rotation.eulerAngles.y);
            for (var seconds = 0f; seconds < Fort.SecondsOfRound; seconds += TestScene.DeltaTime) Step((vehicle, default));

            Assert.That(causes, Is.EqualTo(new Vehicle[] { null }));
        }

        [UnityTest]
        public IEnumerator Bots_mostly_avoid_the_cannonballs_and_the_kraken([Values] BotLevel level)
        {
            TestScene.RestorePhysics();
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions { Weather = WeatherChoice.Sun });
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("PirateHarbour");
            race = Object.FindAnyObjectByType<Race>();
            Random.InitState(1);
            var bots = Object.FindAnyObjectByType<Bots>();
            bots.Choice = (BotChoice)level;
            Object.FindAnyObjectByType<LocalPlayers>().Join(new ScriptedControls());
            Time.captureDeltaTime = 0.25f;
            var hits = new List<(string by, Vehicle bot, float time)>();
            var watched = new HashSet<Vehicle>();
            for (var giveUp = Time.time + 400f; race.Clock.Phase != RacePhase.Over;)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                foreach (var bot in bots.Vehicles.Where(watched.Add))
                    bot.GetComponent<BumpCounter>().HitSomething += hit =>
                    {
                        if (!hit.Other || !hit.Other.TryGetComponent<TimedObstacle>(out var timed) || hits.Any(it => (it.by, it.bot) == (timed.name, bot) && Time.time - it.time < 5f)) return;
                        hits.Add((timed.name, bot, Time.time));
                    };
                yield return null;
            }
            Assert.That(watched.Count, Is.EqualTo(7));
            // Everybody passes all of them in every lap.
            var passed = bots.Vehicles.Count * race.Configuration.Laps;
            var byKraken = hits.Count(hit => hit.by == Kraken.name);
            TestContext.WriteLine($"{level}: {byKraken} hits by the kraken in {passed}, {hits.Count - byKraken} by balls in {passed * Balls.Length}");
            Assert.That(byKraken, Is.LessThan(passed / 4f));
            Assert.That(hits.Count - byKraken, Is.LessThan(passed * Balls.Length / 20f));
        }

        void Step(params (Vehicle, VehicleInput)[] driven)
        {
            race.Step(TestScene.DeltaTime);
            TestScene.Simulate(TestScene.DeltaTime, driven);
        }

        static Vector3 Flat(Vector3 place) => Vector3.ProjectOnPlane(place, Vector3.up);

        float HeightAt(float metres) => track.PoseAt(metres, 0f).position.y;

        static void LeaveOutObstacles()
        {
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
        }
    }
}
