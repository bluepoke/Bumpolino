using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Races against Bots on the race circuit. The whole game runs, but many steps per frame.</summary>
    public class BotTests
    {
        const float SecondsPerFrame = 0.25f;

        Track track;
        Race race;
        LocalPlayers players;
        Bots bots;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return SceneManager.LoadSceneAsync("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            players = Object.FindAnyObjectByType<LocalPlayers>();
            bots = Object.FindAnyObjectByType<Bots>();
            Time.captureDeltaTime = SecondsPerFrame;
            // The same Bots every time.
            Random.InitState(1);
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator A_single_Player_races_against_seven_Bots()
        {
            var player = players.Join(new ScriptedControls());
            yield return WaitUntil(() => race.Clock.Phase == RacePhase.Lights, 6f);
            yield return null;

            Assert.That(race.Standings.Count, Is.EqualTo(8));
            Assert.That(race.Standings[0], Is.SameAs(player), "Bots line up behind");
            Assert.That(race.Standings.Select(vehicle => vehicle.GetComponent<MarkerBearer>().Marker).Distinct().Count(), Is.EqualTo(8));
            Assert.That(bots.Vehicles.Select(vehicle => vehicle.Model).Distinct().Count(), Is.EqualTo(4), "drive all kinds of Vehicles");
            Assert.That(TestScene.AllShown("lap").Length, Is.EqualTo(1), "only Players have a display");
        }

        [UnityTest]
        public IEnumerator Bots_leave_the_places_to_the_Players_until_the_lights_begin()
        {
            players.Join(new ScriptedControls());
            yield return WaitUntil(() => race.Clock.SecondsLeft < 1f, 6f);
            Assert.That(race.Standings.Count, Is.EqualTo(1));

            players.Join(new ScriptedControls());
            yield return WaitUntil(() => race.Clock.Phase == RacePhase.Lights, 6f);
            yield return null;
            Assert.That(race.Standings.Count, Is.EqualTo(8));
            Assert.That(bots.Vehicles.Count, Is.EqualTo(6));
        }

        [UnityTest]
        public IEnumerator All_Bots_finish_a_Race_although_somebody_stands_in_their_way([Values] BotLevel level)
        {
            bots.Level = level;
            players.Join(new ScriptedControls());
            yield return WaitUntil(() => race.Clock.IsRunning, 10f);
            var start = Time.time;
            yield return WaitUntil(() => race.Clock.Phase == RacePhase.LastChance, 300f);
            var winner = Time.time - start;
            yield return WaitUntil(() => race.Clock.Phase == RacePhase.Over, 31f);
            yield return null;

            var bumps = race.Standings.Sum(vehicle => vehicle.GetComponent<BumpCounter>().BumpsTaken);
            TestContext.WriteLine($"{level}: winner after {winner:F0} s, {bumps} Bumps");
            Assert.That(bots.Vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished), Is.EqualTo(7));
            Assert.That(TestScene.Results().Take(7), Has.All.Contains("Bot, Finished!"));
            Assert.That(bumps, Is.InRange(1, 80), "now and then");
        }

        [Test]
        public void The_levels_differ_clearly_in_their_lap_times()
        {
            var seconds = new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard }.Select(SecondsForLap).ToArray();
            TestContext.WriteLine(string.Join(", ", seconds.Select(time => $"{time:F1} s")));
            Assert.That(seconds[0], Is.GreaterThan(seconds[1] * 1.07f));
            Assert.That(seconds[1], Is.GreaterThan(seconds[2] * 1.07f));
        }

        [Test]
        public void A_Bot_that_has_left_out_a_part_goes_back_for_it()
        {
            var vehicle = DriveAlone(BotLevel.Medium, out var bot);
            Drive(vehicle, bot, 5f);
            var passed = race.ProgressOf(vehicle).CheckpointsPassed;
            // Three Checkpoints further on, where it could go on as if nothing had happened.
            var ahead = track.Checkpoints[passed + 3];
            TestScene.Place(vehicle, ahead.Position - ahead.Forward * 3f + Vector3.up * 0.75f, Quaternion.LookRotation(ahead.Forward).eulerAngles.y);
            Drive(vehicle, bot, 1f);
            Assert.That(race.ProgressOf(vehicle).HasMissedCheckpoint, Is.True);

            Drive(vehicle, bot, 20f);
            Assert.That(race.ProgressOf(vehicle).HasMissedCheckpoint, Is.False);
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.GreaterThan(passed + 4));
        }

        [Test]
        public void A_Bot_that_was_pushed_past_a_Checkpoint_goes_back_for_it([Values(-5f, 0f, 5f)] float metresBeside, [Values(3f, 6f)] float metresPast, [Values(-120f, -60f, 60f, 120f)] float turnedBy)
        {
            var vehicle = DriveAlone(BotLevel.Easy, out var bot);
            Drive(vehicle, bot, 5f);
            var passed = race.ProgressOf(vehicle).CheckpointsPassed;
            var missed = track.Checkpoints[race.DueCheckpointOf(vehicle).Value];
            var right = Vector3.Cross(Vector3.up, missed.Forward);
            var turned = Quaternion.LookRotation(missed.Forward).eulerAngles.y + turnedBy;
            // High above, so that being put there doesn't count as passing it or the one before.
            foreach (var up in new[] { 50f, 1.5f })
            {
                TestScene.Place(vehicle, missed.Position + missed.Forward * metresPast + right * metresBeside + Vector3.up * up, turned);
                race.Step(TestScene.DeltaTime);
            }
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.EqualTo(passed));
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * 8f;

            Drive(vehicle, bot, 12f);
            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.GreaterThan(passed));
        }

        [Test]
        public void A_Bot_that_has_finished_drives_on_and_stays_out_of_the_way()
        {
            // Somebody who is still on the way, so that the Race goes on.
            TestScene.Join();
            var vehicle = DriveAlone(BotLevel.Hard, out var bot);
            for (var seconds = 0f; !race.ProgressOf(vehicle).HasFinished; seconds++)
            {
                Assert.That(seconds, Is.LessThan(150f));
                Drive(vehicle, bot, 1f);
            }
            var farthest = 0;
            for (var second = 0; second < 15; second++)
            {
                Drive(vehicle, bot, 1f);
                farthest = Mathf.Max(farthest, track.NearestPoint(vehicle.transform.position));
            }
            Assert.That(farthest, Is.GreaterThan(150), "m past the line");
        }

        [Test]
        public void A_Bot_gets_past_a_wall_that_it_stands_in_front_of()
        {
            var vehicle = DriveAlone(BotLevel.Medium, out var bot);
            Drive(vehicle, bot, 3f);
            var body = vehicle.GetComponent<Rigidbody>();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            wall.localScale = new Vector3(3.5f, 3f, 1f);
            // Before the first puddle.
            const int point = 16;
            TestScene.Place(vehicle, track.CentreLine[point] + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(point)).eulerAngles.y);
            wall.SetPositionAndRotation(vehicle.transform.TransformPoint(0f, 0f, 3.2f), vehicle.transform.rotation);
            Physics.SyncTransforms();
            Drive(vehicle, bot, 15f);

            Assert.That(Vector3.Distance(body.position, wall.position), Is.GreaterThan(20f));
        }

        [Test]
        public void A_Bot_on_the_grass_drives_around_an_Obstacle_between_it_and_the_road([Values(-1.5f, 0f, 1.5f)] float beside)
        {
            var vehicle = DriveAlone(BotLevel.Hard, out _);
            // Without Checkpoints that it has to go back for.
            var bot = new Bot(vehicle, track, BotLevel.Hard, 0);
            var block = FindFixedObstacleBesideGrass();
            // A grandstand stands where it comes from.
            GameObject.Find("Scenery").SetActive(false);
            var point = track.NearestPoint(block.position);
            var outwards = Vector3.ProjectOnPlane(block.position - track.CentreLine[point], Vector3.up).normalized;
            // The way that a Bot backs out after it has hit it.
            var away = Quaternion.LookRotation(track.ForwardAt(point) * 0.4f - outwards);
            TestScene.Place(vehicle, block.position + away * new Vector3(beside, 1.5f, -13f), away.eulerAngles.y);
            Drive(vehicle, bot, 1.5f);

            for (var step = 0; step < 6; step++)
            {
                Assert.That(vehicle.IsDriverless, Is.False, "crashed into it");
                Drive(vehicle, bot, 0.5f);
            }
            var metresAlong = (track.NearestPoint(vehicle.transform.position) - point + track.CentreLine.Count) % track.CentreLine.Count;
            Assert.That(metresAlong, Is.InRange(8, 100), "m past it");
        }

        [Test]
        public void A_Bot_drives_around_the_end_of_a_grandstand_between_it_and_the_road([Values(-6f, 6f)] float beside)
        {
            var vehicle = DriveAlone(BotLevel.Hard, out _);
            var bot = new Bot(vehicle, track, BotLevel.Hard, 0);
            var stand = GameObject.Find("Scenery").transform.Cast<Transform>().First(part => part.name.StartsWith("Grandstand"));
            var point = track.NearestPoint(stand.position);
            var behind = Ground.At(stand.position + stand.forward * 14f + stand.right * beside).Value.point;
            TestScene.Place(vehicle, behind + Vector3.up * 0.75f, Quaternion.LookRotation(-stand.forward).eulerAngles.y);
            Drive(vehicle, bot, 10f);
            Assert.That(vehicle.IsDriverless, Is.False, "crashed into it");
            Assert.That(track.IsBesideRoad(vehicle.transform.position), Is.False, $"at {vehicle.transform.position}, the road is at {track.CentreLine[point]}");
        }

        /// <summary>At the end of the bend behind the hill, where Bots hit it most often.</summary>
        Rigidbody FindFixedObstacleBesideGrass() => Object.FindObjectsByType<Obstacle>()
            .Where(obstacle => obstacle.name.StartsWith("Concrete Block")).Select(obstacle => obstacle.GetComponent<Rigidbody>())
            .OrderBy(body => Mathf.Abs(track.NearestPoint(body.position) - 217)).First();

        [Test]
        public void A_Bot_overtakes_the_moving_Obstacle([Values] BotLevel level)
        {
            var vehicle = DriveAlone(level, out var bot);
            Drive(vehicle, bot, 1f);
            var body = vehicle.GetComponent<Rigidbody>();
            var sweeper = Object.FindAnyObjectByType<MovingObstacle>().GetComponent<Rigidbody>();
            var ahead = track.NearestPoint(sweeper.position);
            // It would have to go back otherwise, because it is put past many Checkpoints.
            bot = new Bot(vehicle, track, level, 0);
            var behind = (ahead - 10 + track.CentreLine.Count) % track.CentreLine.Count;
            TestScene.Place(vehicle, track.RacingLine[behind] + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(behind)).eulerAngles.y);
            Drive(vehicle, bot, 8f);

            Assert.That(Vector3.Dot(body.position - sweeper.position, track.ForwardAt(track.NearestPoint(sweeper.position))), Is.GreaterThan(5f), "m ahead of it");
        }

        [Test]
        public void A_Bot_on_the_way_back_does_not_follow_the_moving_Obstacle([Values(-1f, -0.3f, 0f, 0.3f, 1f)] float beside)
        {
            var vehicle = DriveAlone(BotLevel.Medium, out var bot);
            Drive(vehicle, bot, 5f);
            var passed = race.ProgressOf(vehicle).CheckpointsPassed;
            var sweeper = Object.FindAnyObjectByType<MovingObstacle>().GetComponent<Rigidbody>();
            // At its heels and just as fast.
            TestScene.Place(vehicle, sweeper.position + sweeper.rotation * new Vector3(beside, 0.75f, -3.8f), sweeper.rotation.eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = sweeper.rotation * Vector3.forward * 5f;
            Drive(vehicle, bot, 8f);

            Assert.That(race.ProgressOf(vehicle).CheckpointsPassed, Is.GreaterThan(passed));
            Assert.That(Vector3.Distance(vehicle.transform.position, sweeper.position), Is.GreaterThan(20f), "m away from it");
        }

        float SecondsForLap(BotLevel level)
        {
            var vehicle = DriveAlone(level, out var bot);
            // The first lap begins at rest.
            SecondsUntilLap(2);
            var seconds = SecondsUntilLap(3);
            vehicle.gameObject.SetActive(false);
            return seconds;

            float SecondsUntilLap(int lap)
            {
                var passed = 0f;
                for (; race.ProgressOf(vehicle).LapOf(race.Configuration) < lap; passed += TestScene.DeltaTime)
                {
                    Assert.That(passed, Is.LessThan(100f), $"{level} takes too long");
                    Drive(vehicle, bot, TestScene.DeltaTime);
                }
                return passed;
            }
        }

        Vehicle DriveAlone(BotLevel level, out Bot bot)
        {
            Physics.simulationMode = SimulationMode.Script;
            race.HasRefuelling = false;
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            bot = new Bot(vehicle, track, level, 0, () => race.DueCheckpointOf(vehicle));
            return vehicle;
        }

        void Drive(Vehicle vehicle, Bot bot, float seconds)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / TestScene.DeltaTime); step++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()));
                race.Step(TestScene.DeltaTime);
            }
        }

        static IEnumerator WaitUntil(System.Func<bool> happens, float atMost)
        {
            var giveUp = Time.time + atMost;
            while (!happens())
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                yield return null;
            }
        }
    }
}
