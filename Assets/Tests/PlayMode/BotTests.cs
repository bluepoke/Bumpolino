using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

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
            Assert.That(bots.Vehicles.Select(vehicle => vehicle.Model).Distinct().Count(), Is.EqualTo(Mathf.Min(TestScene.VehicleModels.Length, bots.Vehicles.Count())), "drive all kinds of Vehicles");
            Assert.That(TestScene.AllShown("lap").Length, Is.EqualTo(1), "only Players have a display");
        }

        [UnityTest]
        public IEnumerator Every_Bot_has_a_name_of_its_own_above_its_Vehicle_however_many_there_are([Values(1, 2, 3, 4)] int playerCount)
        {
            // One of them is called like a Bot could be.
            for (var i = 0; i < playerCount; i++) players.Join(new ScriptedControls(), name: i == 0 ? Texts.BotNames[0] : "");
            yield return WaitUntil(() => race.Clock.Phase == RacePhase.Lights, 6f);
            yield return null;
            var names = bots.Vehicles.Select(race.NameOf).ToArray();
            Assert.That(names.Length, Is.EqualTo(8 - playerCount));
            Assert.That(names, Is.Unique);
            Assert.That(names, Is.SubsetOf(Texts.BotNames.Skip(1)));
            yield return null;
            yield return null;
            Assert.That(TestScene.Screen.Query<Label>("name-tag-text").ToList().Select(tag => tag.text), Is.EquivalentTo(names.Append(Texts.BotNames[0])));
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
            bots.Choice = (BotChoice)level;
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
            yield return WaitUntil(() => TestScene.Results().Any(), 10f);
            Assert.That(TestScene.Results().Take(7).ToArray(), Is.EqualTo(race.Standings.Take(7).Select((vehicle, i) => $"{Texts.Get($"position.{i + 1}")}, {race.NameOf(vehicle)}, Finished!").ToArray()));
            Assert.That(bumps, Is.InRange(1, 80), "now and then");
        }

        [UnityTest]
        public IEnumerator Bots_refuel_in_time_and_use_Power_Ups_in_a_whole_Race([Values] BotLevel level)
        {
            bots.Choice = (BotChoice)level;
            race.HasRefuelling = true;
            var limping = new HashSet<Vehicle>();
            var refuelled = new HashSet<Vehicle>();
            var carried = new Dictionary<Vehicle, PowerUp>();
            var used = 0;
            yield return RaceToTheEnd(() =>
            {
                foreach (var vehicle in bots.Vehicles)
                {
                    if (race.ProgressOf(vehicle).IsLimping) limping.Add(vehicle);
                    if (track.IsInRefuellingBay(vehicle.transform.position)) refuelled.Add(vehicle);
                    var now = vehicle.GetComponent<PowerUps>().State.Carried;
                    if (now == PowerUp.None && carried.GetValueOrDefault(vehicle) != PowerUp.None) used++;
                    carried[vehicle] = now;
                }
            });
            TestContext.WriteLine($"{level}: {limping.Count} limped, {used} Power-Ups used");
            // The Race may end just before one that was bumped again and again gets there.
            Assert.That(bots.Vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished), Is.GreaterThanOrEqualTo(6));
            Assert.That(bots.Vehicles.Select(vehicle => race.ProgressOf(vehicle).LapOf(race.Configuration)), Is.All.EqualTo(race.Configuration.Laps), "all are at least in their last lap");
            Assert.That(refuelled.Count, Is.EqualTo(7));
            Assert.That(limping.Count, Is.LessThanOrEqualTo(level == BotLevel.Hard ? 0 : 1));
            Assert.That(used, Is.GreaterThan(3));
        }

        [UnityTest]
        public IEnumerator Bots_finish_without_a_stop_when_refuelling_is_switched_off()
        {
            race.HasRefuelling = false;
            var stopped = false;
            yield return RaceToTheEnd(() => stopped |= bots.Vehicles.Any(vehicle => track.IsInRefuellingBay(vehicle.transform.position)));
            Assert.That(bots.Vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished), Is.EqualTo(7));
            Assert.That(stopped, Is.False);
        }

        [Test]
        public void A_Bot_that_was_pushed_against_the_end_of_the_Pit_Wall_goes_on_past_it_on_the_road([Values(62f, 84f, 95f)] float heading, [Values(0, 2)] int seed)
        {
            var vehicle = DriveAlone(BotLevel.Medium, out var bot, seed: seed);
            TestScene.Place(vehicle, new Vector3(heading > 90f ? -35.4f : -34.9f, 0.75f, -31.5f), heading);
            var point = track.NearestPoint(vehicle.transform.position);
            for (var seconds = 0f; seconds < 12f; seconds += TestScene.DeltaTime)
            {
                Drive(vehicle, bot, TestScene.DeltaTime);
                Assert.That(track.IsInRefuellingBay(vehicle.transform.position), Is.False, $"after {seconds:F1} s");
            }
            Assert.That(track.NearestPoint(vehicle.transform.position) - point, Is.GreaterThan(60).Or.Negative, "doesn't stay there");
        }

        IEnumerator RaceToTheEnd(System.Action observe)
        {
            players.Join(new ScriptedControls());
            yield return WaitUntil(() => race.Clock.IsRunning, 10f);
            var giveUp = Time.time + 330f;
            while (race.Clock.Phase != RacePhase.Over)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                observe();
                yield return null;
            }
        }

        [Test]
        public void A_Bot_leaves_a_Refuelling_Bay_to_the_Player_who_stands_in_it([Values(0, 3, 4, 7)] int number)
        {
            var bay = track.RefuellingBays[number];
            var vehicle = DriveAlone(BotLevel.Hard, out var bot, hasRefuelling: true);
            var player = TestScene.Join();
            // In the way of nobody until it is needed.
            TestScene.Place(player, bay.position + Vector3.up * 0.75f, bay.rotation.eulerAngles.y);
            for (var seconds = 0f; !IsRefuelled(); seconds += 0.5f)
            {
                Assert.That(seconds, Is.LessThan(110f), "never refuels");
                Drive(vehicle, bot, 0.5f);
            }
            Assert.That(player.GetComponent<BumpCounter>().BumpsTaken, Is.Zero);

            bool IsRefuelled() => track.IsInRefuellingBay(vehicle.transform.position) && race.ProgressOf(vehicle).Fuel > 0.6f && race.ProgressOf(vehicle).CheckpointsPassed > 30;
        }

        [Test]
        public void A_Bot_that_takes_over_a_Vehicle_in_a_Refuelling_Bay_finishes_refuelling([Values(0, 3, 7)] int number)
        {
            var vehicle = DriveAlone(BotLevel.Medium, out _, hasRefuelling: true);
            var bay = track.RefuellingBays[number];
            TestScene.Place(vehicle, bay.position + Vector3.up * 0.75f, bay.rotation.eulerAngles.y);
            // Past the start line, as if it had come in to refuel.
            race.Step(TestScene.DeltaTime);
            var progress = race.ProgressOf(vehicle);
            progress.FuelUsed = 0.9f;
            race.Accept(vehicle, progress, 1);

            var standIn = new Bot(vehicle, track, BotLevel.Medium, 0, race);
            Drive(vehicle, standIn, 2f);
            Assert.That(track.IsInRefuellingBay(number, vehicle.transform.position), "stays");
            Drive(vehicle, standIn, 20f);
            Assert.That(race.ProgressOf(vehicle).Fuel, Is.GreaterThan(0.6f));
        }

        [Test]
        public void A_Bot_that_takes_over_during_a_Race_reacts_at_once()
        {
            var vehicle = DriveAlone(BotLevel.Easy, out _);
            Assert.That(new Bot(vehicle, track, BotLevel.Easy, 0, race).ReadInput().Throttle, Is.GreaterThan(0f));
        }

        [Test]
        public void Two_Bots_that_were_pushed_into_the_Pit_Lane_find_the_way_out([Values(0, 3)] int number)
        {
            var first = DriveAlone(BotLevel.Hard, out var bot);
            var second = TestScene.Join();
            var secondBot = new Bot(second, track, BotLevel.Hard, 1, race);
            Drive(first, bot, 1f);
            foreach (var (vehicle, bay) in new[] { (first, number), (second, number + 4) })
                TestScene.Place(vehicle, track.RefuellingBays[bay].position + Vector3.up * 0.75f, track.RefuellingBays[bay].rotation.eulerAngles.y);
            for (var step = 0; step < 12f / TestScene.DeltaTime; step++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (first, bot.ReadInput()), (second, secondBot.ReadInput()));
                race.Step(TestScene.DeltaTime);
            }
            foreach (var vehicle in new[] { first, second })
            {
                Assert.That(track.IsInPitLane(vehicle.transform.position), Is.False);
                Assert.That(track.NearestPoint(vehicle.transform.position), Is.InRange(40, 300), "m past the line");
            }
        }

        [Test]
        public void A_Bot_that_was_pushed_off_the_road_before_the_Pit_Wall_does_not_drive_into_it([Values(512, 515, 518)] int point, [Values(0f, 60f, 105f)] float turnedBy)
        {
            var vehicle = DriveAlone(BotLevel.Medium, out var bot);
            Drive(vehicle, bot, 1f);
            TestScene.Place(vehicle, track.PointBeside(point, -9.5f) + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(point)).eulerAngles.y + turnedBy);
            for (var step = 0; step < 26; step++)
            {
                Drive(vehicle, bot, 0.5f);
                Assert.That(vehicle.IsDriverless, Is.False, "crashed into it");
            }
            Assert.That(track.NearestPoint(vehicle.transform.position), Is.InRange(20, 300), "m past the line");
        }

        [Test]
        public void A_Bot_keeps_a_Power_Up_until_somebody_is_where_it_is_of_use(
            [Values(PowerUp.OilSlick, PowerUp.Shield, PowerUp.GiantCar, PowerUp.BoxingGlove, PowerUp.ScareHorn)] PowerUp kind)
        {
            var vehicle = DriveAlone(BotLevel.Hard, out var bot);
            var other = TestScene.Join();
            Drive(vehicle, bot, 2f);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.TryCollect(kind);
            TestScene.Place(other, track.PointBeside(track.CentreLine.Count / 2, 0f) + Vector3.up * 0.75f, 0f);
            Drive(vehicle, bot, 2f);
            Assert.That(powerUps.State.Carried, Is.EqualTo(kind), "nobody is there");

            var (metres, faster) = kind switch
            {
                PowerUp.OilSlick => (-10f, 0f),
                PowerUp.Shield => (-7f, 6f),
                PowerUp.ScareHorn => (-6f, 0f),
                _ => (10f, 0f)
            };
            TestScene.Place(other, vehicle.transform.TransformPoint(0f, 0.3f, metres), vehicle.transform.eulerAngles.y);
            other.GetComponent<Rigidbody>().linearVelocity = vehicle.GetComponent<Rigidbody>().linearVelocity + vehicle.transform.forward * faster;
            Drive(vehicle, bot, 0.6f);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None));
        }

        [Test]
        public void A_Bot_chases_bees_away_with_the_Scare_Horn()
        {
            var vehicle = DriveAlone(BotLevel.Hard, out var bot);
            Drive(vehicle, bot, 2f);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.Accept(new PowerUpState { Carried = PowerUp.ScareHorn, SecondsLeftOfBees = PowerUpRules.SecondsOfBees });
            Drive(vehicle, bot, 0.6f);
            Assert.That(powerUps.State.HasBees, Is.False);
        }

        [Test]
        public void A_Bot_sends_the_Bee_Swarm_to_the_first_one_but_never_as_the_first_one()
        {
            var vehicle = DriveAlone(BotLevel.Hard, out var bot);
            var other = TestScene.Join();
            Drive(vehicle, bot, 2f);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.TryCollect(PowerUp.BeeSwarm);
            TestScene.Place(other, vehicle.transform.TransformPoint(0f, 0.3f, -15f), vehicle.transform.eulerAngles.y);
            Drive(vehicle, bot, 1f);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.BeeSwarm), "is first");

            race.Accept(other, new RaceProgress { CheckpointsPassed = race.ProgressOf(vehicle).CheckpointsPassed + 5 }, 1);
            Drive(vehicle, bot, 0.6f);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None));
            Assert.That(other.GetComponent<PowerUps>().State.AreBeesComing, Is.True);
        }

        [Test]
        public void A_Bot_swaps_places_with_whoever_is_ahead_but_not_with_somebody_who_stands([Values] bool isStanding)
        {
            var vehicle = DriveAlone(BotLevel.Hard, out var bot);
            var other = TestScene.Join();
            Drive(vehicle, bot, 2f);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.TryCollect(PowerUp.Swap);
            TestScene.Place(other, vehicle.transform.TransformPoint(0f, 0.3f, -15f), vehicle.transform.eulerAngles.y);
            Drive(vehicle, bot, 1f);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.Swap), "is first");

            var ahead = track.NearestPoint(vehicle.transform.position) + 25;
            TestScene.PlaceOnRoad(track, other, ahead);
            // Goes on from there, so that no Checkpoint counts as missed.
            race.Accept(other, race.ProgressOf(vehicle), 1);
            if (!isStanding) other.GetComponent<Rigidbody>().linearVelocity = other.transform.forward * 15f;
            for (var i = 0; i < 40; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, bot.ReadInput()), (other, new VehicleInput { Throttle = isStanding ? 0f : 0.8f }));
                race.Step(TestScene.DeltaTime);
            }
            Assert.That(powerUps.State.Carried, Is.EqualTo(isStanding ? PowerUp.Swap : PowerUp.None));
        }

        [Test]
        public void Bots_who_swap_places_again_and_again_find_their_way_from_there_and_miss_nothing([Values] BotLevel level)
        {
            // They run into those now and then without a Swap too.
            GameObject.Find("Obstacles").SetActive(false);
            var first = DriveAlone(level, out var firstBot);
            var vehicles = new[] { first, TestScene.Join(), TestScene.Join() };
            var all = new[] { firstBot, new Bot(vehicles[1], track, level, 1, race), new Bot(vehicles[2], track, level, 2, race) };
            var swaps = 0;
            foreach (var vehicle in vehicles) vehicle.GetComponent<PowerUps>().Used += () => swaps++;
            var stepsBesideRoad = 0;
            const int Steps = 60 * 90;
            for (var step = 0; step < Steps; step++)
            {
                if (step % 90 == 0) foreach (var vehicle in vehicles) vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
                TestScene.Simulate(TestScene.DeltaTime, vehicles.Select((vehicle, i) => (vehicle, all[i].ReadInput())).ToArray());
                race.Step(TestScene.DeltaTime);
                stepsBesideRoad += vehicles.Count(vehicle => vehicle.IsBesideRoad);
                Assert.That(vehicles.Any(vehicle => race.ProgressOf(vehicle).HasMissedCheckpoint), Is.False);
            }
            var passed = vehicles.Select(vehicle => race.ProgressOf(vehicle).CheckpointsPassed).ToArray();
            TestContext.WriteLine($"{swaps} times, {stepsBesideRoad / 60f:F1} s beside the road, {string.Join(", ", passed)} Checkpoints");
            Assert.That(swaps, Is.GreaterThan(20));
            Assert.That(stepsBesideRoad / (3f * Steps), Is.LessThan(0.02f));
            Assert.That(passed, Is.All.GreaterThan(2 * track.Checkpoints.Count));
            Assert.That(vehicles.Select(vehicle => race.CountsOf(vehicle).Ejections), Is.All.Zero);
        }

        [Test]
        public void A_Bot_lets_the_Magnet_pull_it_along_a_straight_and_stays_on_the_road([Values] BotLevel level)
        {
            var vehicle = DriveAlone(level, out var bot);
            var other = TestScene.Join();
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.TryCollect(PowerUp.Magnet);
            var fastest = 0f;
            for (var seconds = 0f; powerUps.State.Carried == PowerUp.Magnet || powerUps.State.HasMagnet; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(40f), "never uses it");
                // Always a little ahead, until it is pulled there.
                if (powerUps.State.Carried == PowerUp.Magnet) PlaceAhead();
                Drive(vehicle, bot, TestScene.DeltaTime);
                fastest = Mathf.Max(fastest, vehicle.ForwardSpeed);
            }
            Assert.That(fastest, Is.GreaterThan(vehicle.Stats.topSpeed * 0.8f));
            for (var step = 0; step < 30; step++)
            {
                Drive(vehicle, bot, 0.1f);
                Assert.That(vehicle.IsBesideRoad, Is.False);
            }

            void PlaceAhead()
            {
                var point = track.NearestPoint(vehicle.transform.position) + 22;
                TestScene.PlaceOnRoad(track, other, point % track.CentreLine.Count);
                other.GetComponent<Rigidbody>().linearVelocity = other.transform.forward * vehicle.ForwardSpeed;
            }
        }

        [Test]
        public void A_Bot_saves_the_Turbo_for_a_straight([Values] BotLevel level)
        {
            var vehicle = DriveAlone(BotLevel.Hard, out _);
            var powerUps = vehicle.GetComponent<PowerUps>();
            powerUps.TryCollect(PowerUp.Turbo);
            var bot = PutBefore(track.CentreLine.Count, 0, vehicle, level);
            var from = Vector3.zero;
            for (var seconds = 0f; powerUps.State.Carried == PowerUp.Turbo; seconds += TestScene.DeltaTime)
            {
                Assert.That(seconds, Is.LessThan(30f), "never uses it");
                from = vehicle.transform.forward;
                Drive(vehicle, bot, TestScene.DeltaTime);
            }
            var turned = 0f;
            for (var step = 0; step < 10; step++)
            {
                Drive(vehicle, bot, 0.1f);
                turned = Mathf.Max(turned, Vector3.Angle(from, vehicle.transform.forward));
            }
            Assert.That(turned, Is.LessThan(30f), "degrees");
        }

        [Test]
        public void A_Bot_hops_over_a_Vehicle_that_stands_in_its_way_with_the_Jump_Spring()
        {
            var vehicle = DriveAlone(BotLevel.Hard, out _);
            var other = TestScene.Join();
            var bot = PutBefore(520, 25, vehicle, BotLevel.Hard);
            Drive(vehicle, bot, 1f);
            Assert.That(vehicle.ForwardSpeed, Is.GreaterThan(12f));
            TestScene.Place(other, vehicle.transform.TransformPoint(0f, 0f, 12f), vehicle.transform.eulerAngles.y);
            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.JumpSpring);
            Drive(vehicle, bot, 1.5f);
            Assert.That(vehicle.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.None));
            Assert.That(other.GetComponent<BumpCounter>().BumpsTaken, Is.Zero);
            Assert.That(other.transform.InverseTransformPoint(vehicle.transform.position).z, Is.GreaterThan(4f), "m past it");
        }

        [Test]
        public void A_Bot_hops_over_a_puddle_with_the_Jump_Spring()
        {
            var vehicle = DriveAlone(BotLevel.Hard, out _);
            var puddle = track.Puddles[0];
            var bot = PutBefore(Mathf.RoundToInt(puddle.metres), 40, vehicle);
            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.JumpSpring);
            var highest = 0f;
            for (var seconds = 0f; seconds < 20f && highest < 1.5f; seconds += TestScene.DeltaTime)
            {
                Drive(vehicle, bot, TestScene.DeltaTime);
                var place = vehicle.transform.position;
                var point = track.NearestPoint(place);
                var height = Vector3.Dot(place - track.CentreLine[point], track.UpAt(point));
                if (track.IsInPuddle(place - track.UpAt(point) * height)) highest = Mathf.Max(highest, height);
            }
            Assert.That(highest, Is.GreaterThan(1.5f), "m above a puddle");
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

        [Test]
        public void A_Bot_drives_through_a_Power_Up_Crate_on_the_road([Values(150, 296, 405, 520)] int point, [Values(-4.5f, 0f, 4.5f)] float beside)
        {
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            var vehicle = DriveAlone(BotLevel.Medium, out _);
            crate.gameObject.SetActive(true);
            Object.FindAnyObjectByType<MovingObstacle>().gameObject.SetActive(false);
            var bot = PutBefore(point, 60, vehicle);
            // It chooses a place of its own first.
            crate.Step(TestScene.DeltaTime);
            crate.transform.position = track.PointBeside(point, beside) + Vector3.up;
            var powerUps = vehicle.GetComponent<PowerUps>();
            var nearest = 99f;
            for (var seconds = 0f; seconds < 6f && powerUps.State.Carried == PowerUp.None; seconds += TestScene.DeltaTime)
            {
                Drive(vehicle, bot, TestScene.DeltaTime);
                nearest = Mathf.Min(nearest, Vector3.Distance(vehicle.transform.position, crate.transform.position));
                crate.Step(TestScene.DeltaTime);
            }
            Assert.That(powerUps.State.Carried, Is.Not.EqualTo(PowerUp.None), $"never closer than {nearest:F1} m");
        }

        /// <summary>Without Checkpoints that it would have to go back for.</summary>
        Bot PutBefore(int point, int metres, Vehicle vehicle, BotLevel level = BotLevel.Medium)
        {
            var from = (point - metres + track.CentreLine.Count) % track.CentreLine.Count;
            TestScene.Place(vehicle, track.RacingLine[from] + Vector3.up * 0.75f, Quaternion.LookRotation(track.ForwardAt(from)).eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = track.ForwardAt(from) * 12f;
            return new Bot(vehicle, track, level, 0);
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

        Vehicle DriveAlone(BotLevel level, out Bot bot, bool hasRefuelling = false, int seed = 0)
        {
            Physics.simulationMode = SimulationMode.Script;
            TestScene.LeaveOutPowerUpCrates();
            race.HasRefuelling = hasRefuelling;
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            bot = new Bot(vehicle, track, level, seed, race);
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
