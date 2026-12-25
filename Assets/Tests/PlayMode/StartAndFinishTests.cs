using System;
using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Bumpolino.Tests
{
    /// <summary>The traffic-light start, the positions and the end of a Race on the race circuit.</summary>
    public class StartAndFinishTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Track track;
        Race race;
        Vehicle first;
        Vehicle second;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            first = TestScene.Join();
            second = TestScene.Join();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [Test]
        public void Nobody_can_drive_off_before_the_light_turns_green([Values(1f, -1f)] float throttle)
        {
            var places = new[] { first, second }.Select(Metres).ToArray();
            var input = new VehicleInput { Throttle = throttle, Steer = 1f };
            DriveWhile(() => !race.Clock.IsRunning, _ => input, _ => input);
            Assert.That(Metres(first), Is.EqualTo(places[0]).Within(0.1f));
            Assert.That(Metres(second), Is.EqualTo(places[1]).Within(0.1f));

            Drive(1f, _ => input, _ => input);
            Assert.That(Mathf.Abs(Metres(first) - places[0]), Is.GreaterThan(2f));
        }

        [Test]
        public void Good_timing_gives_a_Start_Boost_and_bad_timing_does_not()
        {
            var lead = Metres(first) - Metres(second);
            DriveUntil(1.5f, time => time > 0f ? FullThrottle : default, _ => FullThrottle);
            var gained = Metres(first) - Metres(second) - lead;
            TestContext.WriteLine($"{gained:F1} m gained, {first.ForwardSpeed:F0} instead of {second.ForwardSpeed:F0} m/s");
            Assert.That(gained, Is.InRange(3f, 12f));

            DriveUntil(4f, _ => FullThrottle, _ => FullThrottle);
            Assert.That(first.ForwardSpeed, Is.EqualTo(second.ForwardSpeed).Within(0.5f), "it does not last");
        }

        [Test]
        public void The_positions_follow_the_Vehicles_along_the_road_and_over_the_laps()
        {
            TestScene.WaitForGreen(race);
            Move(second, from: 0, to: 30);
            AssertPositions(ahead: second, behind: first);

            Move(first, from: 0, to: 32);
            AssertPositions(ahead: first, behind: second);

            // Almost a lap later it is right behind the other one.
            Move(first, from: 32, to: track.CentreLine.Count + 20);
            AssertPositions(ahead: first, behind: second);
        }

        [Test]
        public void On_the_start_places_the_order_of_joining_counts()
        {
            var third = TestScene.Join();
            DriveWhile(() =>
            {
                Assert.That(race.Standings, Is.EqualTo(new[] { first, second, third }));
                return !race.Clock.IsRunning;
            }, _ => default, _ => default);
        }

        [Test]
        public void Whoever_crosses_the_line_first_wins_even_within_the_same_step()
        {
            TestScene.StartRace(race);
            var lap = track.CentreLine.Count;
            Move(first, from: 0, to: 5 * lap - 1);
            Move(second, from: 0, to: 5 * lap - 1);
            var line = track.Checkpoints[0];
            Put(first, line.Position - line.Forward * 0.4f);
            Put(second, line.Position - line.Forward * 0.05f);
            race.Step(TestScene.DeltaTime);

            Put(first, line.Position + line.Forward * 0.03f);
            Put(second, line.Position + line.Forward * 0.38f);
            race.Step(TestScene.DeltaTime);

            AssertPositions(ahead: second, behind: first);
            Assert.That(race.ProgressOf(second).FinishPosition, Is.EqualTo(1));
            Assert.That(race.ProgressOf(first).FinishPosition, Is.EqualTo(2));
        }

        [Test]
        public void A_shortcut_gains_no_position_but_the_way_back_counts_again()
        {
            TestScene.StartRace(race);
            var checkpoint = track.CentreLine.Count / track.Checkpoints.Count;
            Move(first, from: 0, to: checkpoint + 2);
            Move(second, from: 0, to: checkpoint + 6);

            // High above, so that it passes nothing on the way.
            Put(second, track.CentreLine[3 * checkpoint - 2] + Vector3.up * 50f);
            race.Step(0.0001f);
            Move(second, from: 3 * checkpoint, to: 3 * checkpoint + 3);
            Assert.That(race.ProgressOf(second).HasMissedCheckpoint, Is.True);
            AssertPositions(ahead: first, behind: second);

            Put(second, track.CentreLine[checkpoint + 8] + Vector3.up * 50f);
            race.Step(0.0001f);
            Put(second, track.CentreLine[checkpoint + 8] + Vector3.up * 0.75f);
            race.Step(0.0001f);
            Assert.That(race.ProgressOf(second).HasMissedCheckpoint, Is.True);
            AssertPositions(ahead: second, behind: first);
        }

        [Test]
        public void Whoever_drives_back_loses_positions()
        {
            TestScene.StartRace(race);
            Move(first, from: 0, to: 30);
            Move(second, from: 0, to: 70);
            for (var i = 70; i >= 25; i--)
            {
                Put(second, track.CentreLine[i] + Vector3.up * 0.75f);
                race.Step(0.0001f);
            }
            AssertPositions(ahead: first, behind: second);
        }

        [UnityTest]
        public IEnumerator Thirty_seconds_after_the_winner_the_Race_is_over_and_the_results_appear()
        {
            TestScene.WaitForGreen(race);
            Move(second, from: 0, to: 5 * track.CentreLine.Count + 2);
            Move(first, from: 0, to: 40);
            yield return null;
            Assert.That(race.ProgressOf(second).FinishPosition, Is.EqualTo(1));
            Assert.That(TestScene.AllShown("position"), Is.EqualTo(new[] { "2nd", "1st" }));
            Assert.That(TestScene.Shown("clock"), Does.Match("^The Race ends in (29|30)$"));
            Assert.That(TestScene.Results(), Is.Empty);

            for (var seconds = 0f; seconds < 29f; seconds += TestScene.DeltaTime) race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.IsRunning, Is.True);

            for (var seconds = 0f; seconds < 1.2f; seconds += TestScene.DeltaTime) race.Step(TestScene.DeltaTime);
            yield return null;
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "1st, Player 2, Finished!", "2nd, Player 1, Lap 1 / 5" }));
            Assert.That(TestScene.Shown("clock"), Is.Empty);
        }

        [Test]
        public void After_the_end_everybody_comes_to_rest_and_the_results_stay()
        {
            TestScene.WaitForGreen(race);
            DriveUntil(2f, _ => FullThrottle, _ => FullThrottle);
            var finish = 5 * track.CentreLine.Count + 2;
            Move(first, from: 0, to: finish);
            Move(second, from: 0, to: finish);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));

            Drive(4f, _ => FullThrottle, _ => FullThrottle);
            Assert.That(first.ForwardSpeed, Is.EqualTo(0f).Within(0.2f));
            Assert.That(race.Standings, Is.EqualTo(new[] { first, second }));
        }

        [UnityTest]
        public IEnumerator The_screen_shows_the_countdown_and_the_traffic_light()
        {
            yield return null;
            Assert.That(TestScene.Shown("clock"), Does.Match("^The Race starts in [45]$"));

            DriveWhile(() => race.Clock.RedLights < 2, _ => default, _ => default);
            yield return null;
            Assert.That(TestScene.CountShown("lamp", "red"), Is.EqualTo(2));
            Assert.That(TestScene.Shown("clock"), Is.Empty);

            TestScene.WaitForGreen(race);
            yield return null;
            Assert.That(TestScene.CountShown("lamp", "green"), Is.EqualTo(3));

            DriveUntil(3f, _ => default, _ => default);
            yield return null;
            Assert.That(TestScene.CountShown("lamp", "green"), Is.Zero, "out of the way");
        }

        [UnityTest]
        public IEnumerator The_screen_tells_whose_Start_Boost_has_worked()
        {
            DriveUntil(0.3f, time => time > 0f ? FullThrottle : default, _ => FullThrottle);
            yield return null;
            Assert.That(TestScene.AllShown("message"), Is.EqualTo(new[] { "Start Boost!" }));

            DriveUntil(3f, _ => FullThrottle, _ => FullThrottle);
            yield return null;
            Assert.That(TestScene.AllShown("message"), Is.Empty);
        }

        [Test]
        public void Nobody_joins_any_more_once_the_winner_has_finished()
        {
            var players = Object.FindAnyObjectByType<LocalPlayers>();
            TestScene.WaitForGreen(race);
            Assert.That(players.CanJoin, Is.True);
            Move(first, from: 0, to: 5 * track.CentreLine.Count + 2);
            race.Step(TestScene.DeltaTime);
            Assert.That(players.CanJoin, Is.False);
        }

        void AssertPositions(Vehicle ahead, Vehicle behind)
        {
            Assert.That(race.Standings, Is.EqualTo(new[] { ahead, behind }));
            Assert.That(race.PositionOf(ahead), Is.EqualTo(1));
            Assert.That(race.PositionOf(behind), Is.EqualTo(2));
        }

        /// <summary>How far along the straight where the Race starts.</summary>
        float Metres(Vehicle vehicle) =>
            Vector3.Dot(vehicle.GetComponent<Rigidbody>().position - track.CentreLine[0], track.ForwardAt(0));

        /// <summary>Carries it along the middle of the road. Points count on after a whole lap.</summary>
        void Move(Vehicle vehicle, int from, int to)
        {
            for (var i = from - 1; i <= to; i++)
            {
                Put(vehicle, track.CentreLine[(i + track.CentreLine.Count) % track.CentreLine.Count] + Vector3.up * 0.75f);
                race.Step(0.0001f);
            }
        }

        static void Put(Vehicle vehicle, Vector3 position) => vehicle.GetComponent<Rigidbody>().position = position;

        void Drive(float seconds, Func<float, VehicleInput> first, Func<float, VehicleInput> second)
        {
            var steps = Mathf.RoundToInt(seconds / TestScene.DeltaTime);
            DriveWhile(() => steps-- > 0, first, second);
        }

        /// <param name="until">Seconds after the green light.</param>
        void DriveUntil(float until, Func<float, VehicleInput> first, Func<float, VehicleInput> second) =>
            DriveWhile(() => !race.Clock.IsRunning || race.Clock.SecondsInPhase < until, first, second);

        /// <param name="ofFirst">What its Player does, by the seconds since the green light. Negative before it.</param>
        void DriveWhile(Func<bool> goesOn, Func<float, VehicleInput> ofFirst, Func<float, VehicleInput> ofSecond)
        {
            for (var step = 0; goesOn(); step++)
            {
                Assert.That(step, Is.LessThan(60 * 60), "takes too long");
                var time = race.Clock.IsRunning ? race.Clock.SecondsInPhase : -1f;
                TestScene.Simulate(TestScene.DeltaTime, (first, ofFirst(time)), (second, ofSecond(time)));
                race.Step(TestScene.DeltaTime);
            }
        }
    }
}
