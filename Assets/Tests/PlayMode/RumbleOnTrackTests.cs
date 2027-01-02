using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Two Players with a gamepad each, in a Race that only moves on when a test says so.</summary>
    public class RumbleOnTrackTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        readonly RumblingGamepad[] gamepads = new RumblingGamepad[2];
        Race race;
        Vehicle[] vehicles;

        [SetUp]
        public void AddDevices()
        {
            devices.Setup();
            for (var i = 0; i < gamepads.Length; i++) gamepads[i] = InputSystem.AddDevice<RumblingGamepad>();
        }

        [UnityTearDown]
        public IEnumerator RemoveDevices()
        {
            Time.captureDeltaTime = 0f;
            yield return SceneManager.LoadSceneAsync("TestArea");
            devices.TearDown();
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Only_the_gamepad_of_whoever_has_crashed_rumbles_and_it_fades_out([Values(0, 1)] int player)
        {
            yield return StartRace();
            Crash(vehicles[player]);
            yield return null;
            Assert.That(gamepads[player].IsRumbling, Is.True);
            yield return Wait(1f);
            Assert.That(gamepads[player].IsRumbling, Is.False);
            Assert.That(gamepads[1 - player].Strengths, Is.Empty);
        }

        [UnityTest]
        public IEnumerator The_Crash_of_somebody_else_is_only_felt_by_the_Player_who_has_hit_them()
        {
            yield return StartRace();
            var other = TestScene.JoinFromElsewhere(race, playerNumber: 3, pc: 1);
            TestScene.PlaceOnRoad(race.Track, other, 200f);
            yield return Wait(0.2f);
            Crash(other);
            yield return Wait(0.2f);
            Assert.That(gamepads.SelectMany(gamepad => gamepad.Strengths), Is.Empty);
            other.GetComponent<Ejection>().CutShort();
            other.GetComponent<Ejection>().Step(EjectionRules.SecondsOfProtection);

            yield return Meet(vehicles[0], other, speed: 6f);
            Assert.That(gamepads[0].Strengths, Is.Empty, "a light Bump");
            Crash(other);
            yield return null;
            Assert.That(vehicles[0].IsDriverless, Is.False);
            Assert.That(gamepads[0].IsRumbling, Is.True);
            Assert.That(gamepads[1].Strengths, Is.Empty);
        }

        [UnityTest]
        public IEnumerator The_Crash_of_somebody_who_was_only_touched_is_not_felt()
        {
            yield return StartRace();
            var other = TestScene.JoinFromElsewhere(race);
            var touches = new List<float>();
            vehicles[0].GetComponent<BumpCounter>().HitSomething += hit => { if (hit.Other) touches.Add(hit.Speed); };
            yield return Meet(vehicles[0], other, speed: 3f, gap: 0.5f);
            Assert.That(touches, Is.Not.Empty.And.All.LessThan(BumpRules.WeakestBump));
            Crash(other);
            yield return Wait(0.2f);
            Assert.That(other.IsDriverless, Is.True);
            Assert.That(gamepads[0].Strengths, Is.Empty);
        }

        [UnityTest]
        public IEnumerator A_hard_hit_without_a_Crash_is_felt_less()
        {
            yield return StartRace();
            var other = TestScene.JoinFromElsewhere(race);
            yield return Meet(vehicles[0], other, speed: 14f);
            Assert.That(vehicles[0].IsDriverless || other.IsDriverless, Is.False);
            Assert.That(gamepads[0].Strengths, Is.Not.Empty);
            var hardest = gamepads[0].Strengths.Max();
            Crash(vehicles[0]);
            yield return null;
            Assert.That(gamepads[0].Strengths.Last(), Is.GreaterThan(hardest));
        }

        [UnityTest]
        public IEnumerator Neither_coming_down_after_a_flight_nor_something_loose_on_the_road_is_felt()
        {
            yield return StartRace();
            TestScene.PlaceOnRoad(race.Track, vehicles[0], 50f, height: 6f);
            yield return Wait(1.5f);
            Assert.That(gamepads[0].Strengths, Is.Empty, "landed");

            var cone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cone.AddComponent<Rigidbody>().mass = 5f;
            cone.AddComponent<LooseObstacle>();
            yield return Meet(vehicles[0], cone.transform, speed: 14f);
            Assert.That(gamepads[0].Strengths, Is.Empty, "pushed away");
        }

        [UnityTest]
        public IEnumerator Nobody_feels_anything_if_it_is_switched_off()
        {
            new GameOptions { HasRumble = false }.Save();
            yield return StartRace();
            foreach (var vehicle in vehicles) Crash(vehicle);
            yield return Wait(0.2f);
            yield return Tap(gamepads[0].startButton);
            yield return SceneManager.LoadSceneAsync("TestArea");
            Assert.That(gamepads.SelectMany(gamepad => gamepad.Strengths), Is.Empty);
        }

        [UnityTest]
        public IEnumerator It_stops_when_the_Pause_Menu_opens_and_does_not_go_on_afterwards()
        {
            yield return StartRace();
            Crash(vehicles[0]);
            yield return null;
            Assert.That(gamepads[0].IsRumbling, Is.True);
            yield return Tap(gamepads[1].startButton);
            Assert.That(Time.timeScale, Is.Zero, "paused");
            Assert.That(gamepads[0].IsRumbling, Is.False);
            yield return Tap(gamepads[1].startButton);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return null;
            Assert.That(gamepads[0].IsRumbling, Is.False);
        }

        [UnityTest]
        public IEnumerator It_stops_for_whoever_has_finished_and_for_everybody_at_the_end()
        {
            yield return StartRace(laps: 1);
            TestScene.DriveLap(race, vehicles[0]);
            foreach (var vehicle in vehicles) Crash(vehicle);
            yield return null;
            Assert.That(gamepads[0].Strengths, Is.Empty);
            Assert.That(gamepads[1].IsRumbling, Is.True);

            TestScene.Drive(race, vehicles[0], 3, race.Track.CentreLine.Count + 3);
            Assert.That(race.ProgressOf(vehicles[0]).HasFinished, Is.True);
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return null;
            Assert.That(gamepads[1].IsRumbling, Is.False);
            vehicles[1].GetComponent<Ejection>().CutShort();
            vehicles[1].GetComponent<Ejection>().Step(EjectionRules.SecondsOfProtection);
            var before = gamepads[1].Strengths.Count;
            Crash(vehicles[1]);
            yield return null;
            Assert.That(gamepads[1].Strengths.Count, Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator It_stops_when_the_Track_goes_away()
        {
            yield return StartRace();
            Crash(vehicles[0]);
            yield return null;
            Assert.That(gamepads[0].IsRumbling, Is.True);
            SceneManager.LoadScene("TestArea");
            yield return null;
            Assert.That(gamepads[0].IsRumbling, Is.False);
        }

        [UnityTest]
        public IEnumerator An_unplugged_gamepad_is_left_alone()
        {
            yield return StartRace();
            Crash(vehicles[0]);
            yield return null;
            Assert.That(gamepads[0].IsRumbling, Is.True);
            InputSystem.RemoveDevice(gamepads[0]);
            var before = gamepads[0].Strengths.Count;
            yield return Wait(1f);
            Assert.That(gamepads[0].Strengths.Count, Is.EqualTo(before));
        }

        IEnumerator StartRace(int laps = 5)
        {
            var players = gamepads.Select(gamepad => new PlayerChoice(new DeviceShare(gamepad))).ToArray();
            new RaceSetup(players, new GameOptions { Track = "RaceCircuit", Laps = laps, Bots = null }).StartRace();
            yield return null;
            yield return null;
            Physics.simulationMode = SimulationMode.Script;
            Time.captureDeltaTime = TestScene.DeltaTime;
            race = Object.FindAnyObjectByType<Race>();
            vehicles = Object.FindAnyObjectByType<LocalPlayers>().Vehicles.ToArray();
            Assert.That(vehicles.Length, Is.EqualTo(2));
            foreach (var vehicle in vehicles) vehicle.GetComponent<PlayerControls>().enabled = false;
            TestScene.LeaveOutPowerUpCrates();
            TestScene.StartRace(race);
            yield return null;
        }

        static void Crash(Vehicle who) => Assert.That(who.GetComponent<Ejection>().TryBegin(new Impact(20f, 0f, othersShareOfWeight: 1f)), Is.True);

        /// <summary>Drives straight into something on the road.</summary>
        IEnumerator Meet(Vehicle vehicle, Component other, float speed, float gap = 2.2f)
        {
            var pose = race.Track.PoseAt(50f, 0f);
            var (forward, place) = (pose.rotation * Vector3.forward, pose.position + Vector3.up * TestScene.RideHeight);
            TestScene.Place(other, place + forward * (3.8f + gap), pose.rotation.eulerAngles.y);
            TestScene.Place(vehicle, place, pose.rotation.eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = forward * speed;
            // Until they have only just met.
            yield return Wait(gap / speed + 0.1f);
        }

        IEnumerator Wait(float seconds)
        {
            for (var time = 0f; time < seconds; time += TestScene.DeltaTime)
            {
                foreach (var one in race.Standings) one.Step(default, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
                yield return null;
            }
        }

        IEnumerator Tap(ButtonControl button)
        {
            devices.Press(button, queueEventOnly: true);
            yield return null;
            devices.Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
        }
    }
}
