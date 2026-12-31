using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>What a Player can still do after they are out of a Knockout.</summary>
    public class BalloonOnTrackTests
    {
        static readonly VehicleInput Press = new VehicleInput { UsePowerUp = true };

        Track track;
        Race race;

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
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
        public IEnumerator Only_a_Player_who_is_out_gets_a_Balloon_first_with_somebody_of_the_same_PC()
        {
            var (anna, bot, ben) = (TestScene.Join("Anna"), TestScene.JoinFromElsewhere(race), TestScene.Join("Ben"));
            var other = TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            DriveLap(other, bot, anna);
            Assert.That(ben.IsOut, Is.True);
            race.Step(TestScene.DeltaTime);
            Assert.That(ben.GetComponent<Balloon>().Above, Is.EqualTo(anna), "although she is behind two Bots");
            Assert.That(new[] { anna, bot, other }.Any(vehicle => vehicle.GetComponent<Balloon>().IsThere), Is.False);

            DriveLap(other, anna);
            race.Step(TestScene.DeltaTime);
            Assert.That(bot.IsOut, Is.True);
            Assert.That(bot.GetComponent<Balloon>().IsThere, Is.False);
            yield return null;
            Assert.That(bot.GetComponent<EjectorSeat>().Balloon, Is.Null);
        }

        [UnityTest]
        public IEnumerator Nobody_hovers_any_more_whose_PC_has_left([Values] bool isInBalloonAlready)
        {
            var (anna, ben, bot) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.JoinFromElsewhere(race));
            var (lost, staying) = (TestScene.JoinFromElsewhere(race, playerNumber: 3, pc: 7), TestScene.JoinFromElsewhere(race, playerNumber: 4, pc: 8));
            var balloon = lost.GetComponent<Balloon>();
            var seat = lost.GetComponent<EjectorSeat>();
            TestScene.StartRace(race);
            race.enabled = false;
            if (!isInBalloonAlready) race.Leave(7);
            DriveLap(anna, ben, bot, staying);
            Assert.That(lost.IsOut, Is.True);
            race.Step(BalloonRules.SecondsToOpen + 1f);
            yield return null;
            Assert.That(balloon.IsThere, Is.EqualTo(isInBalloonAlready));
            Assert.That(seat.Balloon ? 1 : 0, Is.EqualTo(isInBalloonAlready ? 1 : 0));
            if (isInBalloonAlready) race.Leave(7);
            race.Step(TestScene.DeltaTime);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That(balloon.IsThere, Is.False);
            Assert.That(seat.Balloon ? 1 : 0, Is.Zero);
            Assert.That(lost.GetComponentsInChildren<Renderer>().All(part => part.forceRenderingOff), Is.True, "nor is the Driver to be seen");

            DriveLap(anna, ben, bot);
            race.Step(TestScene.DeltaTime);
            Assert.That(staying.GetComponent<Balloon>().IsThere, Is.True, "another PC is still there");
        }

        [UnityTest]
        public IEnumerator Steering_takes_it_to_another_Vehicle_and_it_hovers_a_little_in_front_of_that()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            var balloon = carl.GetComponent<Balloon>();
            Step(carl, default);
            Assert.That(balloon.Above, Is.EqualTo(anna));
            Step(carl, new VehicleInput { Steer = -1f });
            Assert.That(balloon.Above, Is.EqualTo(ben));

            TestScene.PlaceOnRoad(track, ben, 100f);
            Physics.SyncTransforms();
            var ahead = ben.transform.InverseTransformPoint(balloon.Place);
            Assert.That(ahead.z, Is.InRange(3f, 8f));
            Assert.That(Mathf.Abs(ahead.x), Is.LessThan(track.RoadWidth / 2f));
            Step(carl, default);
            Step(carl, new VehicleInput { Steer = 1f });
            Assert.That(balloon.Above, Is.EqualTo(anna));
            yield return null;
        }

        [UnityTest]
        public IEnumerator A_tomato_lands_where_its_shadow_was_a_second_before_and_hits_whoever_is_there([Values("nobody", "shielded", "hit")] string who)
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            TestScene.PlaceOnRoad(track, anna, 60f);
            TestScene.PlaceOnRoad(track, ben, 200f);
            Wait(carl, BalloonRules.SecondsToOpen + 0.1f);
            Step(carl, Press);
            var tomato = Tomato.All.Single();
            var place = tomato.transform.position;
            Assert.That(Tomato.IsAt(place), Is.False, "still in the air");
            Assert.That(tomato.HasLanded, Is.False);

            if (who != "nobody") ben.transform.position = ben.GetComponent<Rigidbody>().position = place + Vector3.up * TestScene.RideHeight;
            if (who == "shielded") ben.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 9f });
            Physics.SyncTransforms();
            Wait(carl, 0.9f);
            Assert.That(ben.TomatoesTaken, Is.EqualTo(0));
            Wait(carl, 0.2f);
            Assert.That(Tomato.IsAt(place), Is.True);
            Assert.That(tomato.transform.position, Is.EqualTo(place));
            Assert.That((ben.TomatoesTaken, race.CountsOf(carl).DriversHit), Is.EqualTo(who == "hit" ? (1, 1) : (0, 0)));
            Assert.That((race.CountsOf(ben).BumpsTaken, race.CountsOf(carl).BumpsCaused, anna.TomatoesTaken), Is.EqualTo((0, 0, 0)), "it is no Bump");

            Wait(carl, 4.7f);
            Assert.That(Tomato.IsAt(place), Is.True);
            Wait(carl, 0.3f);
            Assert.That(Tomato.IsAt(place), Is.False, "dried up");
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(Tomato.All, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Whoever_drives_on_as_before_is_hit_if_it_was_dropped_at_the_right_moment()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            // On a straight.
            TestScene.PlaceOnRoad(track, anna, 40f);
            TestScene.PlaceOnRoad(track, ben, 300f);
            var body = anna.GetComponent<Rigidbody>();
            Wait(carl, BalloonRules.SecondsToOpen + 0.1f);
            var balloon = carl.GetComponent<Balloon>();
            for (var i = 0; i < 300 && Mathf.Abs(anna.transform.InverseTransformPoint(balloon.Place).x) > 0.4f; i++) Step(carl, default);
            body.linearVelocity = anna.transform.forward * 20f;
            Step(carl, Press);
            for (var i = 0; i < 66; i++)
            {
                body.linearVelocity = anna.transform.forward * 20f;
                Physics.Simulate(TestScene.DeltaTime);
                Step(carl, default);
            }
            Assert.That(anna.TomatoesTaken, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator The_road_is_slippery_where_it_has_landed_but_not_for_a_Shield([Values] bool isShielded)
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            TestScene.PlaceOnRoad(track, anna, 60f);
            TestScene.PlaceOnRoad(track, ben, 200f);
            Wait(carl, BalloonRules.SecondsToOpen + 0.1f);
            Step(carl, Press);
            var place = Tomato.All.Single().transform.position;
            Wait(carl, 1.1f);
            // One wheel in it.
            TestScene.Place(ben, place + Vector3.up * TestScene.RideHeight - ben.transform.rotation * new Vector3(0.9f, 0f, 1.2f), ben.transform.eulerAngles.y);
            if (isShielded) ben.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 9f });
            TestScene.Simulate(0.3f, (ben, default));
            Assert.That(ben.GetComponent<PowerUps>().State.IsSlipping, Is.EqualTo(!isShielded));
            Assert.That(ben.TomatoesTaken, Is.EqualTo(0), "came too late for that");
            yield return null;
        }

        [UnityTest]
        public IEnumerator The_ejector_seat_leads_to_a_Balloon_with_the_Player_Marker_and_the_Player_Name_that_touches_nothing()
        {
            var (anna, ben) = (TestScene.Join("Anna"), TestScene.Join("Ben"));
            var carl = TestScene.Join();
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            race.enabled = false;
            race.Step(0.01f);
            Time.captureDeltaTime = 1f / 30f;
            var seat = carl.GetComponent<EjectorSeat>();
            var helmet = carl.transform.Find("Look/Driver/Head/Helmet").GetComponent<Renderer>();
            var before = helmet.transform.position;
            for (var i = 0; i < 90; i++)
            {
                race.Step(1f / 30f);
                yield return null;
                Assert.That(helmet.forceRenderingOff, Is.False, "to be seen all the time");
                Assert.That(Vector3.Distance(helmet.transform.position, before), Is.LessThan(5f), "without a jump");
                before = helmet.transform.position;
            }
            Assert.That(seat.Balloon.IsOpen, Is.True);
            Assert.That(seat.Balloon.GetComponentsInChildren<Collider>(), Is.Empty);
            Assert.That(seat.Balloon.GetComponentsInChildren<Rigidbody>(), Is.Empty);
            Assert.That(Vector3.Distance(helmet.transform.position, seat.Balloon.transform.position), Is.LessThan(3f), "in the basket");
            var marker = carl.GetComponent<MarkerBearer>().Marker;
            var cloth = seat.Balloon.transform.Find("Envelope").GetComponent<Renderer>().material;
            Assert.That(Vector4.Distance(cloth.GetColor("_BaseColor"), marker.Colour), Is.LessThan(0.01f));
            Assert.That(cloth.GetTexture("_SymbolMap"), Is.EqualTo(marker.Symbol));
            var place = carl.GetComponent<Balloon>().Place;
            Assert.That(Vector3.Distance(Vector3.Scale(seat.Balloon.transform.position - place, new Vector3(1f, 0f, 1f)), Vector3.zero), Is.LessThan(1.5f), "where the Host has it");
            Assert.That(TestScene.Screen.Q("names").Children().Count(tag => tag.visible), Is.EqualTo(3), "the Player Marker alone without a Player Name");

            // Back in, as a PC that follows the Host could be told.
            race.Accept(carl, new RaceProgress { CheckpointsPassed = 3 }, 3);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That(seat.Balloon == null, Is.True);
            Assert.That(Object.FindObjectsByType<BalloonLook>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(Vector3.Distance(helmet.transform.position, carl.transform.position), Is.LessThan(2.5f));
        }

        [UnityTest]
        public IEnumerator Whoever_was_a_giant_is_none_any_more_in_the_Balloon()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            carl.GetComponent<PowerUps>().TryCollect(PowerUp.GiantCar);
            carl.Step(Press, TestScene.DeltaTime);
            TestScene.Simulate(1f, (carl, default));
            Assert.That(carl.transform.localScale.x, Is.GreaterThan(1.2f));
            DriveLap(anna, ben);
            Assert.That(carl.IsOut, Is.True);
            Assert.That(carl.transform.localScale.x, Is.EqualTo(1f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Nobody_in_a_Balloon_holds_a_Swap_or_takes_part_in_one()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            carl.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            DriveLap(anna, ben);
            Assert.That(carl.IsOut, Is.True);
            Assert.That(carl.GetComponent<PowerUps>().State.Carried, Is.EqualTo(PowerUp.None), "lost with the Vehicle");
            Assert.That(carl.GetComponent<PowerUps>().TryCollect(PowerUp.Swap), Is.False);

            // Carl's Vehicle stands right behind the others.
            TestScene.PlaceOnRoad(track, anna, 100f);
            TestScene.PlaceOnRoad(track, ben, 90f);
            carl.transform.position = track.CentreLine[80];
            Physics.SyncTransforms();
            var places = new[] { anna, ben, carl }.Select(vehicle => vehicle.transform.position).ToArray();
            Step(carl, default);
            Step(carl, Press);
            Assert.That(new[] { anna, ben, carl }.Select(vehicle => vehicle.GetComponent<PowerUps>().State.Swaps), Is.All.Zero);
            Assert.That(new[] { anna, ben, carl }.Select((vehicle, i) => Vector3.Distance(vehicle.transform.position, places[i])), Is.All.LessThan(1f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator It_turns_transparent_in_front_of_a_Vehicle_and_is_solid_otherwise()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            race.enabled = false;
            Time.captureDeltaTime = 1f / 30f;
            for (var i = 0; i < 100; i++)
            {
                race.Step(1f / 30f);
                yield return null;
            }
            var look = carl.GetComponent<EjectorSeat>().Balloon;
            var camera = Camera.main;
            camera.GetComponent<SharedZoom>().enabled = false;
            TestScene.PlaceOnRoad(track, ben, 300f);
            var middle = look.transform.TransformPoint(0f, 4.2f, 0f);
            foreach (var (from, isInFront) in new[] { (middle + (middle - anna.transform.position).normalized * 20f, true), (anna.transform.position + Vector3.up * 30f - look.transform.forward * 30f + look.transform.right * 60f, false) })
            {
                camera.transform.position = from;
                camera.transform.LookAt(anna.transform);
                for (var i = 0; i < 15; i++) yield return null;
                Assert.That(look.Opacity, isInFront ? Is.LessThan(0.5f) : Is.EqualTo(1f));
                Assert.That(look.transform.Find("Envelope").GetComponent<Renderer>().material.GetFloat("_Opacity"), Is.EqualTo(look.Opacity));
            }
        }

        [UnityTest]
        public IEnumerator Whoever_is_hit_swears_and_the_display_shows_when_the_next_tomato_is_ready()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            var heard = new List<(Sound sound, Vehicle vehicle)>();
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, vehicle) => heard.Add((sound, vehicle));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            race.enabled = false;
            TestScene.PlaceOnRoad(track, anna, 60f);
            TestScene.PlaceOnRoad(track, ben, 200f);
            yield return null;
            Wait(carl, 1.6f);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That(Slot.ClassListContains("tomato") && Slot.ClassListContains("not-ready"), Is.True);
            Assert.That(Slot.Q<Label>().text, Is.EqualTo("1"));
            Wait(carl, 1f);
            yield return null;
            Assert.That(Slot.ClassListContains("not-ready"), Is.False);
            Assert.That(heard.Count(what => what == (Sound.Balloon, carl)), Is.EqualTo(1));

            Step(carl, Press);
            var place = Tomato.All.Single().transform.position;
            yield return null;
            Assert.That(Slot.Q<Label>().text, Is.EqualTo("8"));
            ben.transform.position = ben.GetComponent<Rigidbody>().position = place + Vector3.up * TestScene.RideHeight;
            Physics.SyncTransforms();
            Assert.That(ben.GetComponent<SwearingDriver>().IsSwearing, Is.False);
            Wait(carl, 1.1f);
            for (var i = 0; i < 2; i++) yield return null;
            Assert.That(ben.GetComponent<SwearingDriver>().IsSwearing, Is.True);
            Assert.That(anna.GetComponent<SwearingDriver>().IsSwearing, Is.False);
            Assert.That(ben.transform.Find("Look/Driver/Head/Helmet/Tomato").gameObject.activeInHierarchy, Is.True);
            Assert.That(heard.Select(what => what.sound), Is.SupersetOf(new[] { Sound.Tomato, Sound.Splat }));
            Assert.That(heard, Has.Member((Sound.Swearing, ben)));
        }

        [UnityTest]
        public IEnumerator When_nobody_of_a_PC_is_still_in_its_camera_follows_the_Balloons()
        {
            var zoom = Object.FindAnyObjectByType<SharedZoom>();
            var own = new[] { TestScene.Join(), TestScene.Join() };
            var others = Enumerable.Range(0, 3).Select(_ => TestScene.JoinFromElsewhere(race)).ToArray();
            TestScene.StartRace(race);
            race.enabled = false;
            DriveLap(others.Append(own[0]).ToArray());
            DriveLap(others);
            // Each to another one.
            Step(own[0], default);
            Step(own[0], new VehicleInput { Steer = -1f });
            race.Step(3f);
            Assert.That(own.Select(vehicle => vehicle.GetComponent<Balloon>().Above), Is.EqualTo(new[] { others[1], others[0] }));
            Assert.That(zoom.Followed, Is.EquivalentTo(others.Take(2)));

            TestScene.PlaceOnRoad(track, others[0], 100f);
            TestScene.PlaceOnRoad(track, others[1], 110f);
            Time.captureDeltaTime = 1f / 30f;
            for (var i = 0; i < 200; i++)
            {
                race.Step(1f / 30f);
                yield return null;
            }
            foreach (var vehicle in own)
            {
                var place = zoom.GetComponent<Camera>().WorldToViewportPoint(vehicle.GetComponent<EjectorSeat>().Balloon.Top);
                Assert.That(place.z > 0f && place.x is > 0f and < 1f && place.y is > 0f and < 1f, Is.True, $"{place}");
            }
        }

        [UnityTest]
        public IEnumerator A_PC_that_follows_the_Host_has_the_Balloon_and_the_tomato_where_the_Host_has_them()
        {
            var (anna, ben, carl) = (TestScene.Join("Anna"), TestScene.Join("Ben"), TestScene.Join("Carl"));
            TestScene.StartRace(race);
            DriveLap(anna, ben);
            race.enabled = false;
            var balloon = carl.GetComponent<Balloon>();
            var now = (float)race.SecondsSinceGreen;
            var state = new BalloonState { IsThere = true, Above = race.MarkerOf(ben), ReadyAt = now + 4f };
            balloon.Accept(state);
            Assert.That(balloon.Above, Is.EqualTo(ben));
            Assert.That(balloon.SecondsToTomato, Is.EqualTo(4f).Within(0.01f));

            var tomato = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<Tomato>("Assets/Prefabs/Tomato.prefab"), balloon.Place, Quaternion.identity);
            tomato.Accept(now - 0.5f, race.MarkerOf(carl));
            Assert.That(tomato.HasLanded, Is.False);
            tomato.Accept(now - 1.5f, race.MarkerOf(carl));
            Assert.That(Tomato.IsAt(tomato.transform.position), Is.True);
            tomato.Accept(now - 7f, race.MarkerOf(carl));
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(tomato != null, Is.True, "only the Host takes it away");
            Assert.That(Tomato.IsAt(tomato.transform.position), Is.False);
        }

        static VisualElement Slot => TestScene.Screen.Query("power-up").ToList().Last();

        /// <summary>Lets the one in the Balloon do something for one step.</summary>
        void Step(Vehicle vehicle, VehicleInput input)
        {
            vehicle.Step(input, TestScene.DeltaTime);
            race.Step(TestScene.DeltaTime);
        }

        void Wait(Vehicle vehicle, float seconds)
        {
            for (var i = 0; i < Mathf.RoundToInt(seconds / TestScene.DeltaTime); i++) Step(vehicle, default);
        }

        void DriveLap(params Vehicle[] vehicles) => TestScene.DriveLap(race, vehicles);
    }
}
