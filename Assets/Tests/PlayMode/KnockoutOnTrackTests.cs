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
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>What happens to whoever is out of a Knockout, and to the others.</summary>
    public class KnockoutOnTrackTests
    {
        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit", withRefuelling: true);
            TestScene.LeaveOutPowerUpCrates();
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            race.IsKnockout = true;
        }

        [TearDown]
        public void RestorePhysics()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator The_last_one_of_every_lap_is_out_until_one_is_left()
        {
            var vehicles = Enumerable.Range(0, 4).Select(_ => TestScene.Join()).ToArray();
            TestScene.StartRace(race);
            Assert.That((race.Laps, race.HasRefuelling), Is.EqualTo((3, false)));
            yield return null;

            DriveLap(vehicles[2], vehicles[0]);
            Assert.That(race.StillIn, Is.EquivalentTo(vehicles));
            DriveLap(vehicles[3]);
            Assert.That(race.StillIn, Is.EquivalentTo(vehicles.Except(new[] { vehicles[1] })));
            Assert.That((race.PositionOf(vehicles[1]), race.LapOfGoingOut(vehicles[1])), Is.EqualTo((4, 1)));
            DriveLap(vehicles[2], vehicles[0]);
            Assert.That(vehicles[3].IsOut, Is.True);
            Assert.That(race.Clock.IsRunning, Is.True);
            DriveLap(vehicles[2]);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(race.Standings, Is.EqualTo(new[] { vehicles[2], vehicles[0], vehicles[3], vehicles[1] }));
            Assert.That(vehicles.Select(race.ProgressOf).Any(progress => progress.FuelUsed > 0f), Is.False);
        }

        [UnityTest]
        public IEnumerator When_the_last_chance_is_over_only_the_first_one_has_not_been_thrown_out()
        {
            var vehicles = Enumerable.Range(0, 4).Select(_ => TestScene.Join()).ToArray();
            TestScene.StartRace(race);
            for (var lap = 0; lap < 3; lap++) DriveLap(vehicles[1]);
            Drive(vehicles[3], -2, 60);
            Drive(vehicles[0], -2, 40);
            Drive(vehicles[2], -2, 20);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.LastChance));
            race.Step(31f);
            race.Step(TestScene.DeltaTime);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            Assert.That(race.StillIn, Is.EqualTo(new[] { vehicles[1] }));
            Assert.That(race.Standings, Is.EqualTo(new[] { vehicles[1], vehicles[3], vehicles[0], vehicles[2] }));
            Assert.That(vehicles.Any(vehicle => vehicle.GetComponent<Balloon>().IsThere), Is.False, "there is nobody left to throw at");
            Assert.That(vehicles.Select(race.AwardOf), Has.None.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Whoever_is_out_is_in_nobodys_way_and_goes_nowhere_but_is_still_known()
        {
            var (first, last) = (TestScene.Join("Anna"), TestScene.Join("Ben"));
            var third = TestScene.Join();
            TestScene.StartRace(race);
            last.GetComponent<PowerUps>().TryCollect(PowerUp.Shield);
            last.Step(new VehicleInput { UsePowerUp = true }, TestScene.DeltaTime);
            Assert.That(last.GetComponent<PowerUps>().State.IsShielded, Is.True);
            TestScene.PlaceOnRoad(track, last, 40f);
            DriveLap(first, third);
            Assert.That(last.IsOut, Is.True, "a Shield does not help");
            var place = last.transform.position;

            // Right through it.
            TestScene.PlaceOnRoad(track, first, 30f);
            first.GetComponent<Rigidbody>().linearVelocity = first.transform.forward * 20f;
            var isTouched = false;
            first.GetComponent<BumpCounter>().HitSomething += hit => isTouched |= !hit.IsOnGround;
            for (var i = 0; i < 90; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (first, new VehicleInput { Throttle = 1f }), (last, new VehicleInput { Throttle = 1f, Steer = 0.5f }));
                race.Step(TestScene.DeltaTime);
            }
            Assert.That(isTouched, Is.False);
            Assert.That(first.ForwardSpeed, Is.GreaterThan(15f));
            Assert.That(Vector3.Distance(last.transform.position, place), Is.LessThan(0.01f), "no Reset either");
            Assert.That(last.Input.Steer, Is.EqualTo(0.5f), "what its Player wants");
            Assert.That(last.SecondsOut, Is.EqualTo(1.5f).Within(0.1f));
            Assert.That((race.PlayerNameOf(last), race.PositionOf(last)), Is.EqualTo(("Ben", 3)));
            var counts = race.CountsOf(last);
            Assert.That((counts.Ejections, counts.BumpsTaken), Is.EqualTo((0, 0)), "it is no Crash");
            yield return null;
        }

        [UnityTest]
        public IEnumerator No_Power_Up_goes_for_whoever_is_out_and_their_bees_are_gone([Values(PowerUp.Magnet, PowerUp.BoxingGlove)] PowerUp carried)
        {
            var (first, second, last) = (TestScene.Join(), TestScene.Join(), TestScene.Join());
            TestScene.StartRace(race);
            last.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfBees = 3f });
            TestScene.PlaceOnRoad(track, last, 40f);
            DriveLap(first, second);
            Assert.That(last.IsOut, Is.True);
            Assert.That(last.GetComponent<PowerUps>().State.HasBees, Is.False);

            TestScene.PlaceOnRoad(track, first, 28f);
            var powerUps = first.GetComponent<PowerUps>();
            powerUps.TryCollect(carried);
            first.Step(new VehicleInput { UsePowerUp = true }, TestScene.DeltaTime);
            Assert.That(powerUps.State.Carried, Is.EqualTo(carried));
            first.Step(default, TestScene.DeltaTime);
            TestScene.PlaceOnRoad(track, second, 40f);
            Physics.SyncTransforms();
            first.Step(new VehicleInput { UsePowerUp = true }, TestScene.DeltaTime);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None), "for somebody still in at the same place");
            yield return null;
        }

        [UnityTest]
        public IEnumerator A_Swap_just_before_the_end_of_a_lap_saves_the_last_one()
        {
            var (second, last) = DriveLapExceptForTheEnd();
            last.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            var places = (second.transform.position, last.transform.position);
            for (var i = 0; i < 120 && race.StillIn.Count() == 3; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (second, new VehicleInput { Throttle = 1f }), (last, new VehicleInput { Throttle = 1f, UsePowerUp = true }));
                race.Step(TestScene.DeltaTime);
                if (i > 0) continue;
                Assert.That(Vector3.Distance(last.transform.position, places.Item1), Is.LessThan(1f));
                Assert.That(Vector3.Distance(second.transform.position, places.Item2), Is.LessThan(1f));
                Assert.That(race.StillIn.Count(), Is.EqualTo(3), "nobody has finished the lap with it");
            }
            Assert.That((last.IsOut, second.IsOut), Is.EqualTo((false, true)));
            Assert.That(race.ProgressOf(last).CheckpointsPassed, Is.EqualTo(track.Checkpoints.Count + 1));
            Assert.That((race.PositionOf(last), race.PositionOf(second)), Is.EqualTo((2, 3)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator A_Swap_comes_too_late_for_whoever_is_out_in_the_same_moment()
        {
            var (second, last) = DriveLapExceptForTheEnd();
            last.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            var place = last.transform.position;
            last.Step(new VehicleInput { UsePowerUp = true }, TestScene.DeltaTime);
            TestScene.PlaceOnRoad(track, second, 2f);
            race.Step(TestScene.DeltaTime);
            Assert.That((last.IsOut, second.IsOut), Is.EqualTo((true, false)));
            race.Step(TestScene.DeltaTime);
            Assert.That(Vector3.Distance(last.transform.position, place), Is.LessThan(0.5f));
            Assert.That(race.StillIn, Has.No.Member(last));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Whoever_has_no_Driver_or_was_just_Reset_is_out_like_anybody_else([Values] bool isReset)
        {
            var vehicles = Enumerable.Range(0, 3).Select(_ => TestScene.Join()).ToArray();
            TestScene.StartRace(race);
            TestScene.PlaceOnRoad(track, vehicles[2], 40f, height: isReset ? -30f : 0f);
            if (!isReset) vehicles[2].GetComponent<Ejection>().TryBegin(new Impact(0f, 30f));
            DriveLap(vehicles[0]);
            Drive(vehicles[1], -2, track.CentreLine.Count - 3);
            // Until just before it is put back onto the road, or until the Driver is in the air.
            if (isReset) race.Step(1.9f);
            Drive(vehicles[1], track.CentreLine.Count - 3, track.CentreLine.Count + 3);
            Assert.That(vehicles[2].IsOut, Is.True);
            Assert.That(vehicles[2].IsDriverless, Is.False);
            race.Step(3f);
            Assert.That(race.StillIn.Count(), Is.EqualTo(2));
            yield return null;
        }

        [UnityTest]
        public IEnumerator A_sign_shows_who_is_the_last_one_from_the_middle_of_a_lap_on()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            var middle = track.CentreLine.Count / 2;
            Drive(anna, -2, middle - 20);
            Drive(carl, -2, middle - 60);
            yield return null;
            Assert.That(TextOfLast, Is.Empty);
            Drive(anna, middle - 20, middle + 20);
            yield return null;
            Assert.That(TextOfLast, Is.EqualTo("Ben is last"));
            Assert.That(TestScene.CountShown("place", "threatened"), Is.EqualTo(1), "their number shows it too");
            Drive(ben, -2, middle);
            yield return null;
            Assert.That(TextOfLast, Is.EqualTo("Carl is last"));

            DriveLap(anna, ben);
            Assert.That(carl.IsOut, Is.True);
            yield return null;
            Assert.That(TextOfLast, Is.Empty, "a new lap");
        }

        [UnityTest]
        public IEnumerator Nobody_sees_anything_more_of_a_Bot_that_is_out_than_the_ejector_seat()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.JoinFromElsewhere(race));
            TestScene.StartRace(race);
            Drive(anna, -2, 30);
            Drive(ben, -2, 40);
            Drive(carl, -2, 20);

            var body = carl.transform.Find("Look/Body").GetComponent<Renderer>();
            var helmet = carl.transform.Find("Look/Driver/Head/Helmet").GetComponent<Renderer>();
            var before = helmet.transform.position.y;
            DriveLap(anna, ben);
            race.enabled = false;
            race.Step(0.5f);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That((body.forceRenderingOff, helmet.forceRenderingOff), Is.EqualTo((true, false)));
            Assert.That(helmet.transform.position.y, Is.GreaterThan(before + 4f), "flies upwards");

            race.Step(3f);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That(carl.GetComponentsInChildren<Renderer>().All(part => part.forceRenderingOff), Is.True);
        }

        [UnityTest]
        public IEnumerator A_Player_who_is_out_is_told_so_and_then_what_to_do_in_the_Balloon()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            race.enabled = false;
            race.Step(0.5f);
            yield return null;
            Assert.That(TestScene.AllShown("lap"), Is.EqualTo(new[] { "Lap 2/2", "Lap 2/2", "You are out!" }));
            Assert.That(TestScene.Screen.Q("messages").Children().Where(TestScene.IsShown), Is.Empty, "nothing hides those who are still in");
            Assert.That(TestScene.Screen.Q("places").Children().Count(TestScene.IsShown), Is.EqualTo(2));
            race.Step(2f);
            yield return null;
            Assert.That(TestScene.AllShown("lap").Last(), Is.EqualTo("Tomatoes away!"));
            Assert.That(TestScene.Screen.Q("messages").Children().Where(TestScene.IsShown), Is.Empty);
            race.Step(3f);
            yield return null;
            Assert.That(TestScene.AllShown("lap").Last(), Is.EqualTo("Out"));
        }

        [UnityTest]
        public IEnumerator A_PC_that_follows_the_Host_takes_a_Vehicle_out_and_puts_it_back_when_told_so()
        {
            var (first, second, third) = (TestScene.Join(), TestScene.Join(), TestScene.Join());
            TestScene.StartRace(race);
            // The Host decides everything.
            race.enabled = false;
            race.Accept(new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = 40f }, 40d, 0f);
            TestScene.PlaceOnRoad(track, third, 40f);
            var place = third.transform.position;
            var isOut = race.ProgressOf(third);
            (isOut.OutAtPosition, isOut.WentOutAt) = (3, 39f);
            race.Accept(third, isOut, 3);
            Assert.That(third.SecondsOut, Is.EqualTo(1f).Within(0.01f));
            Assert.That(race.StillIn, Is.EquivalentTo(new[] { first, second }));
            TestScene.Simulate(1f, (third, new VehicleInput { Throttle = 1f }));
            Assert.That(Vector3.Distance(third.transform.position, place), Is.LessThan(0.01f));
            yield return null;
            Assert.That(third.transform.Find("Look/Body").GetComponent<Renderer>().forceRenderingOff, Is.True);

            race.Accept(third, new RaceProgress { CheckpointsPassed = 3 }, 3);
            Assert.That(third.IsOut, Is.False);
            TestScene.Simulate(2f, (third, new VehicleInput { Throttle = 1f }));
            Assert.That(third.ForwardSpeed, Is.GreaterThan(5f), "drives on");
            Assert.That(third.transform.position.y, Is.EqualTo(place.y).Within(1f), "on the road, not through it");
            yield return null;
            Assert.That(third.GetComponentsInChildren<Renderer>().Any(part => part.forceRenderingOff), Is.False);
        }

        [UnityTest]
        public IEnumerator The_camera_follows_those_of_this_PC_who_are_still_in_and_then_whom_their_Balloons_are_in_front_of()
        {
            var zoom = Object.FindAnyObjectByType<SharedZoom>();
            var own = new[] { TestScene.Join(), TestScene.Join() };
            var others = new[] { TestScene.JoinFromElsewhere(race), TestScene.JoinFromElsewhere(race) };
            TestScene.StartRace(race);
            race.enabled = false;
            Assert.That(zoom.Followed, Is.EquivalentTo(own));
            DriveLap(own[0], others[0], others[1]);
            race.Step(0.5f);
            Assert.That(zoom.Followed, Is.EquivalentTo(own), "to see the ejector seat");
            race.Step(3f);
            Assert.That(zoom.Followed, Is.EqualTo(new[] { own[0] }));
            DriveLap(others);
            race.Step(3f);
            Assert.That(zoom.Followed, Is.EqualTo(new[] { others[0] }));

            TestScene.PlaceOnRoad(track, others[0], 100f);
            for (var i = 0; i < 240; i++) zoom.Follow(TestScene.DeltaTime);
            var place = zoom.GetComponent<Camera>().WorldToViewportPoint(others[0].transform.position);
            Assert.That(place.z > 0f && place.x is > 0f and < 1f && place.y is > 0f and < 1f, Is.True, $"{place}");
            yield return null;
        }

        [UnityTest]
        public IEnumerator In_a_Half_it_is_the_same([Values] bool isOtherStillIn)
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return LoadRaceCircuit();
            var own = new[] { TestScene.Join(), TestScene.Join() };
            var others = new[] { TestScene.JoinFromElsewhere(race), TestScene.JoinFromElsewhere(race) };
            yield return null;
            TestScene.StartRace(race);
            race.enabled = false;
            DriveLap(own[0], others[0], others[1]);
            if (!isOtherStillIn) DriveLap(others);
            race.Step(3f);
            var followed = SplitScreen.Views.Select(view => view.Camera.GetComponent<SharedZoom>().Followed).ToArray();
            Assert.That(followed, Has.Length.EqualTo(2));
            Assert.That(followed[0], Is.EqualTo(new[] { isOtherStillIn ? own[0] : others[0] }));
            Assert.That(followed[1], Is.EqualTo(followed[0]), "in front of whom its Balloon is");
        }

        [UnityTest]
        public IEnumerator An_ejector_seat_is_heard_but_no_Crash_and_no_Power_Up_and_the_engine_is_silent()
        {
            var (anna, ben, carl) = (TestScene.Join(), TestScene.Join(), TestScene.Join());
            var heard = new List<(Sound, Vehicle)>();
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, vehicle) => heard.Add((sound, vehicle));
            TestScene.StartRace(race);
            carl.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            yield return null;
            DriveLap(anna, ben);
            heard.Clear();
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(heard.Where(what => what.Item2 == carl).Select(what => what.Item1), Is.EquivalentTo(new[] { Sound.EjectorSeat, Sound.Scream }));
        }

        [UnityTest]
        public IEnumerator The_results_say_in_which_lap_everybody_was_out()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            DriveLap(ben);
            race.Step(TestScene.DeltaTime);
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Over));
            for (var i = 0; i < 600 && TestScene.Results().Length == 0; i++) yield return null;
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "1st, Ben, Won!", "2nd, Anna, Out in lap 2", "3rd, Carl, Out in lap 1" }));
        }

        static string TextOfLast => TestScene.Screen.Q("last") is { } sign && TestScene.IsShown(sign) ? sign.Q<Label>().text : "";

        void DriveLap(params Vehicle[] vehicles) => TestScene.DriveLap(race, vehicles);

        /// <summary>One has finished the lap. The other two are about to, one behind the other.</summary>
        (Vehicle second, Vehicle last) DriveLapExceptForTheEnd()
        {
            var (first, second, last) = (TestScene.Join(), TestScene.Join(), TestScene.Join());
            TestScene.StartRace(race);
            DriveLap(first);
            TestScene.PlaceOnRoad(track, first, 80f);
            Drive(second, -2, track.CentreLine.Count - 12);
            Drive(last, -2, track.CentreLine.Count - 30);
            // Onto their wheels.
            TestScene.Simulate(0.3f, (second, default), (last, default));
            race.Step(TestScene.DeltaTime);
            Assert.That((race.PositionOf(second), race.PositionOf(last)), Is.EqualTo((2, 3)));
            return (second, last);
        }

        void Drive(Vehicle vehicle, int from, int to) => TestScene.Drive(race, vehicle, from, to);
    }
}
