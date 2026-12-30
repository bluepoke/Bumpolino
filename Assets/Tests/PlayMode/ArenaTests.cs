using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What holds for a Derby in every Arena, faster than real time.</summary>
    [TestFixture("Scrapyard"), TestFixture("BumperCarRink")]
    public class ArenaTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        readonly string scene;
        Derby derby;
        Arena arena;

        public ArenaTests(string scene) => this.scene = scene;

        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            yield return TestScene.Load(scene);
            derby = Object.FindAnyObjectByType<Derby>();
            arena = Object.FindAnyObjectByType<Arena>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Restore()
        {
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [Test]
        public void Eight_Vehicles_start_at_the_edge_facing_the_middle_and_none_is_better_off()
        {
            var vehicles = Join(8);
            foreach (var vehicle in vehicles)
            {
                Assert.That(arena.RoomAt(vehicle.transform.position), Is.InRange(2.5f, 5f), "at the edge");
                Assert.That(Vector3.Angle(vehicle.transform.forward, arena.Middle - Flat(vehicle)), Is.LessThan(20f), "faces the middle");
                Assert.That(vehicles.Where(other => other != vehicle).Min(other => Vector3.Distance(Flat(other), Flat(vehicle))), Is.GreaterThan(5f));
            }
            var metres = vehicles.Select(vehicle => Vector3.Distance(Flat(vehicle), arena.Middle)).ToArray();
            Assert.That(metres.Max() / metres.Min(), Is.LessThan(1.2f), "all are about as far from the middle");
        }

        [Test]
        public void Two_Vehicles_start_far_from_each_other()
        {
            var vehicles = Join(2);
            Assert.That(Vector3.Distance(Flat(vehicles[0]), Flat(vehicles[1])), Is.GreaterThan(35f));
        }

        [Test]
        public void A_Start_Boost_leads_nobody_straight_into_anybody_at_once()
        {
            const float SecondsAlone = 0.9f;
            var vehicles = Join(8);
            var touched = false;
            TestScene.WaitForGreen(derby);
            foreach (var vehicle in vehicles) vehicle.GetComponent<BumpCounter>().HitSomething += hit => touched |= hit.Other;
            Drive(SecondsAlone, vehicles, FullThrottle);
            Assert.That(vehicles, Has.All.Matches<Vehicle>(vehicle => derby.ProgressOf(vehicle).HasTriedStartBoost && vehicle.ForwardSpeed > 25f));
            Assert.That(touched, Is.False);
        }

        [Test]
        public void Nobody_gets_out_however_fast_and_high_they_fly([Values] bool isGiant)
        {
            var vehicle = Join(1)[0];
            var body = vehicle.GetComponent<Rigidbody>();
            TestScene.StartRace(derby);
            for (var way = 0; way < 16; way++)
                foreach (var upwards in new[] { 0f, 10.5f, 18f })
                {
                    var outwards = Quaternion.Euler(0f, way * 22.5f, 0f) * Vector3.forward;
                    TestScene.Place(vehicle, arena.Inside(arena.Middle + outwards * 100f, 8f) + Vector3.up * TestScene.RideHeight, way * 22.5f);
                    vehicle.GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfGiant = isGiant ? 5f : 0f });
                    body.linearVelocity = outwards * 36f + Vector3.up * upwards;
                    for (var step = 0; step < 150; step++)
                    {
                        TestScene.Simulate(TestScene.DeltaTime, (vehicle, FullThrottle));
                        Assert.That(arena.RoomAt(body.position), Is.GreaterThan(0f), $"gets out at {body.position}");
                    }
                }
        }

        [Test]
        public void An_ejected_Driver_lands_inside()
        {
            var vehicle = Join(1)[0];
            var ejection = vehicle.GetComponent<Ejection>();
            for (var way = 0; way < 16; way++)
            {
                var heading = way * 22.5f;
                TestScene.Place(vehicle, arena.Inside(arena.Middle + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * 100f, 3f) + Vector3.up * TestScene.RideHeight, heading);
                vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * 20f;
                Assert.That(ejection.TryBegin(new Impact(20f, 20f)));
                Assert.That(arena.RoomAt(ejection.DriverPlace), Is.GreaterThan(0.3f));
                while (ejection.State.Phase != EjectionPhase.Seated) TestScene.Simulate(TestScene.DeltaTime, (vehicle, default));
            }
        }

        [Test]
        public void A_Reset_leads_to_a_free_place_nearby_facing_the_middle()
        {
            var vehicles = Join(8);
            TestScene.StartRace(derby);
            var lying = vehicles[0];
            var place = Open + new Vector3(12f, TestScene.RideHeight, 6f);
            for (var i = 1; i < 8; i++) TestScene.Place(vehicles[i], Open + Vector3.right * (2f + 3f * i) + Vector3.forward * 7f + Vector3.up * TestScene.RideHeight, 0f);
            TestScene.Place(lying, place, 0f);
            lying.transform.rotation = lying.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, 0f, 180f);
            for (var seconds = 0f; seconds < 2.1f; seconds += TestScene.DeltaTime) derby.Step(TestScene.DeltaTime);

            Assert.That(lying.IsOverturned, Is.False);
            Assert.That(Vector3.Distance(Flat(lying), Flat(place)), Is.InRange(1f, 16f), "nearby, but not where others are");
            Assert.That(vehicles.Skip(1).Min(other => Vector3.Distance(Flat(other), Flat(lying))), Is.GreaterThan(4f), "is free");
            Assert.That(arena.RoomAt(lying.transform.position), Is.GreaterThan(3f));
            Assert.That(Vector3.Angle(lying.transform.forward, arena.Middle - Flat(lying)), Is.LessThan(1f));
        }

        [Test]
        public void Whoever_stands_alone_is_turned_the_right_way_up_where_they_are()
        {
            var lying = Join(1)[0];
            TestScene.StartRace(derby);
            var place = Open + new Vector3(12f, TestScene.RideHeight, 6f);
            TestScene.Place(lying, place, 0f);
            lying.transform.rotation = lying.GetComponent<Rigidbody>().rotation = Quaternion.Euler(0f, 0f, 180f);
            for (var seconds = 0f; seconds < 2.1f; seconds += TestScene.DeltaTime) derby.Step(TestScene.DeltaTime);
            Assert.That(lying.IsOverturned, Is.False);
            Assert.That(Vector3.Distance(Flat(lying), Flat(place)), Is.LessThan(0.1f));
        }

        [Test]
        public void Three_Power_Up_Crates_are_there_at_random_places_all_over_the_Arena()
        {
            var crates = Object.FindObjectsByType<PowerUpCrate>();
            Assert.That(crates.Length, Is.EqualTo(3));
            var vehicle = Join(1)[0];
            var powerUps = vehicle.GetComponent<PowerUps>();
            var places = new List<Vector3>();
            // So many that it is no matter of luck whether they come everywhere.
            for (var round = 0; round < 40; round++)
                foreach (var crate in crates)
                {
                    foreach (var one in crates) one.Step(TestScene.DeltaTime);
                    var taken = crate.transform.position;
                    powerUps.Accept(default);
                    TestScene.Place(vehicle, taken, 0f);
                    crate.Step(TestScene.DeltaTime);
                    Assert.That(crate.IsThere, Is.False, "was taken");
                    for (var seconds = 0f; !crate.IsThere && seconds < 20f; seconds += TestScene.DeltaTime) crate.Step(TestScene.DeltaTime);
                    Assert.That(crate.IsThere, "is back");
                    Assert.That(Vector3.Distance(crate.transform.position, taken), Is.GreaterThan(1f), "elsewhere");
                    Assert.That(arena.RoomAt(crate.transform.position), Is.GreaterThan(1.5f));
                    Assert.That(crates.Where(other => other != crate).Min(other => Vector3.Distance(other.transform.position, crate.transform.position)), Is.GreaterThan(4f));
                    places.Add(crate.transform.position - arena.Middle);
                }
            Assert.That(places.Select(place => (place.x > 0f, place.z > 0f, new Vector2(place.x / arena.Size.x, place.z / arena.Size.y).magnitude > 0.33f)).Distinct().Count(), Is.EqualTo(8), "near the middle and far from it on all sides");
        }

        [Test]
        public void Whoever_Bumps_or_Crashes_into_somebody_gets_the_points_for_it()
        {
            var vehicles = Join(3);
            TestScene.StartRace(derby);
            Ram(vehicles[2], vehicles[0], 10f);
            Assert.That(vehicles.Select(vehicle => derby.ScoreOf(vehicle).Points), Is.EqualTo(new[] { 0, 0, 1 }));
            Assert.That(derby.Standings[0], Is.EqualTo(vehicles[2]));

            Drive(1.5f, vehicles, default);
            TestScene.Place(vehicles[2], Open + new Vector3(12f, TestScene.RideHeight, 0f), 0f);
            // Or else the impact would eject both of them.
            vehicles[1].GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 5f });
            Ram(vehicles[1], vehicles[0], 34f);
            Assert.That(vehicles.Select(vehicle => derby.ScoreOf(vehicle).Points), Is.EqualTo(new[] { 0, 3, 1 }), "a Crash is no Bump as well");
            Assert.That(derby.Standings, Is.EqualTo(new[] { vehicles[1], vehicles[2], vehicles[0] }));
        }

        [Test]
        public void Whoever_rams_somebody_and_is_ejected_gives_them_no_points()
        {
            var vehicles = Join(2);
            TestScene.StartRace(derby);
            // Only the one that rams is ejected.
            vehicles[0].GetComponent<PowerUps>().Accept(new PowerUpState { SecondsLeftOfShield = 5f });
            Ram(vehicles[1], vehicles[0], 34f);
            Assert.That(vehicles[1].IsDriverless, "there was a Crash");
            Assert.That(vehicles.Select(vehicle => derby.ScoreOf(vehicle).Points), Is.All.Zero);
        }

        [Test]
        public void Nobody_gets_anything_for_a_Crash_into_an_Obstacle_or_after_the_end()
        {
            var vehicles = Join(2);
            TestScene.StartRace(derby);
            var block = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Concrete Block.prefab"), Open, Quaternion.identity);
            TestScene.Place(vehicles[0], Open + new Vector3(0f, TestScene.RideHeight, -9f), 0f);
            vehicles[0].GetComponent<Rigidbody>().linearVelocity = Vector3.forward * 24f;
            Drive(0.5f, vehicles, default);
            Assert.That(vehicles[0].IsDriverless, "there was a Crash");
            Object.DestroyImmediate(block);
            End();
            Drive(1f, vehicles, default);
            Ram(vehicles[0], vehicles[1], 10f);
            Assert.That(vehicles.Select(vehicle => derby.ScoreOf(vehicle).Points), Is.All.Zero);
        }

        [Test]
        public void Everything_ends_at_once_after_three_minutes()
        {
            var vehicles = Join(2);
            TestScene.WaitForGreen(derby);
            for (var seconds = 0f; seconds < 179f; seconds += TestScene.DeltaTime) derby.Step(TestScene.DeltaTime);
            Assert.That(derby.Clock.IsRunning);
            for (var seconds = 0f; seconds < 1.1f; seconds += TestScene.DeltaTime) derby.Step(TestScene.DeltaTime);
            Assert.That(derby.Clock.Phase, Is.EqualTo(RacePhase.Over));
            Drive(1f, vehicles, FullThrottle);
            Assert.That(vehicles, Has.All.Matches<Vehicle>(vehicle => Mathf.Abs(vehicle.ForwardSpeed) < 0.5f), "nobody drives on");
        }

        [Test]
        public void The_whole_Arena_fits_into_the_picture([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            var view = Camera.main;
            view.aspect = screenShape;
            var all = view.GetComponent<SharedZoom>().FullTrackView;
            view.transform.SetPositionAndRotation(all.position, all.rotation);
            var seen = arena.Outline.Select(view.WorldToViewportPoint).ToArray();
            Assert.That(seen.All(point => point.z > view.nearClipPlane && point.z < view.farClipPlane));
            Assert.That(seen.Min(point => Mathf.Min(point.x, point.y)), Is.GreaterThan(0f));
            Assert.That(seen.Max(point => Mathf.Max(point.x, point.y)), Is.LessThan(1f));
        }

        [Test]
        public void The_Shared_Zoom_shows_all_Players_and_what_is_around_them([Values(1, 2, 4)] int count)
        {
            const float MetresAround = 20f;
            var view = Camera.main;
            view.aspect = 16f / 9f;
            var zoom = view.GetComponent<SharedZoom>();
            var vehicles = Join(count);
            var bots = vehicles.Select((vehicle, i) => derby.NewBot(vehicle, BotLevel.Hard, i)).ToArray();
            zoom.Follow(TestScene.DeltaTime);
            TestScene.StartRace(derby);
            var (around, inFull, highest) = (0, 0, 0f);
            for (var step = 0; step < 30 * 60; step++)
            {
                TestScene.Simulate(TestScene.DeltaTime, vehicles.Select((vehicle, i) => (vehicle, bots[i].ReadInput())).ToArray());
                derby.Step(TestScene.DeltaTime);
                zoom.Follow(TestScene.DeltaTime);
                highest = Mathf.Max(highest, view.transform.position.y / zoom.FullTrackView.position.y);
                foreach (var vehicle in vehicles)
                {
                    Assert.That(IsSeen(view, vehicle.transform.position), $"loses sight of {vehicle.transform.position}");
                    for (var way = 0; way < 8; way++)
                    {
                        around++;
                        if (IsSeen(view, arena.Inside(vehicle.transform.position + Quaternion.Euler(0f, 45f * way, 0f) * Vector3.forward * MetresAround, 0.5f))) inFull++;
                    }
                }
            }
            TestContext.WriteLine($"{count}: sees {inFull / (float)around:P1} of what is around, at most {highest:P0} of the height with everything");
            Assert.That(inFull / (float)around, Is.GreaterThan(0.97f));
            Assert.That(highest, Is.LessThan(1.1f), "hardly ever farther than needed for everything");
        }

        [UnityTest]
        public IEnumerator In_a_Split_Screen_each_Half_shows_its_own_Player_with_their_points()
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return LoadArena();
            var vehicles = Join(2);
            yield return null;
            Assert.That(SplitScreen.Views.Count, Is.EqualTo(2));
            foreach (var view in SplitScreen.Views) view.Camera.aspect = 8f / 9f;
            TestScene.StartRace(derby);
            Ram(vehicles[1], vehicles[0], 10f);
            foreach (var view in SplitScreen.Views)
            {
                for (var i = 0; i < 180; i++) view.Camera.GetComponent<SharedZoom>().Follow(TestScene.DeltaTime);
                Assert.That(IsSeen(view.Camera, view.Owner.transform.position));
            }
            yield return null;
            Assert.That(TestScene.AllShown("lap"), Is.EqualTo(new[] { "Points: 0", "Points: 1" }));
        }

        [UnityTest]
        public IEnumerator Every_Player_sees_their_points_and_the_time_left_and_the_result_in_the_end()
        {
            var vehicles = Join(2);
            yield return null;
            Assert.That(TestScene.Shown("clock"), Does.StartWith("The Derby starts in "));
            TestScene.WaitForGreen(derby);
            derby.Step(55.5f);
            Ram(vehicles[1], vehicles[0], 10f);
            yield return null;
            Assert.That(TestScene.AllShown("lap"), Is.EqualTo(new[] { "Points: 0", "Points: 1" }));
            Assert.That(TestScene.Shown("clock"), Does.Match("^2:0[0-9]$"));
            Assert.That(TestScene.AllShown("place"), Is.EqualTo(new[] { "2", "1" }));

            End();
            yield return null;
            Assert.That(TestScene.Shown("clock"), Is.Empty);
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "1st, Player 2, Points: 1", "2nd, Player 1, Points: 0" }));
        }

        /// <summary>Level ground with room all around.</summary>
        Vector3 Open => arena.Middle + (scene == "Scrapyard" ? new Vector3(0f, 0f, -22f) : Vector3.zero);

        void End()
        {
            derby.Step(200f);
            derby.Step(TestScene.DeltaTime);
            derby.Step(TestScene.DeltaTime);
            Assert.That(derby.Clock.Phase, Is.EqualTo(RacePhase.Over));
        }

        /// <summary>Drives straight into the side of a Vehicle that stands on level ground.</summary>
        [UnityTest]
        public IEnumerator A_Cup_ends_with_its_winners_on_a_podium_that_nothing_hides([Values(16f / 9f, 5f / 4f)] float screenShape)
        {
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions(), new Cup(new[] { scene }, 1));
            yield return TestScene.Load(scene, withObstacles: true);
            derby = Object.FindAnyObjectByType<Derby>();
            arena = derby.Arena;
            var picture = new RenderTexture(Mathf.RoundToInt(720 * screenShape), 720, 24);
            Camera.main.targetTexture = picture;
            Join(3);
            TestScene.StartRace(derby);
            derby.Step(200f);
            derby.Step(TestScene.DeltaTime);
            derby.Step(10f);
            yield return null;
            yield return null;

            var ceremony = Object.FindAnyObjectByType<CupCeremony>();
            Assert.That(ceremony.IsShowing);
            var celebrated = ceremony.GetComponentsInChildren<Vehicle>();
            Assert.That(celebrated.Length, Is.EqualTo(3));
            var view = Camera.main;
            foreach (var place in celebrated.Select(vehicle => vehicle.transform.position))
            {
                Assert.That(arena.RoomAt(place), Is.GreaterThan(3f), "inside");
                Assert.That(place.y, Is.InRange(1.2f, 4f), "on a step above the ground");
                Assert.That(IsSeen(view, place), "in the picture");
                var inFront = Physics.RaycastAll(view.transform.position, place - view.transform.position, Vector3.Distance(place, view.transform.position));
                // What keeps Vehicles inside can't be seen.
                Assert.That(inFront.Where(hit => !hit.rigidbody && !hit.collider.GetComponentInParent<Arena>()).Select(hit => hit.collider.name), Is.Empty, "nothing hides them");
            }
            view.targetTexture = null;
            Object.Destroy(picture);
        }

        void Ram(Vehicle ramming, Vehicle standing, float speed)
        {
            TestScene.Place(standing, Open + Vector3.up * TestScene.RideHeight, 90f);
            TestScene.Place(ramming, Open + new Vector3(0f, TestScene.RideHeight, -5f), 0f);
            ramming.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * speed;
            Drive(0.4f, new[] { ramming, standing }, default);
        }

        void Drive(float seconds, Vehicle[] vehicles, VehicleInput input)
        {
            for (var passed = 0f; passed < seconds; passed += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, vehicles.Select(vehicle => (vehicle, input)).ToArray());
                derby.Step(TestScene.DeltaTime);
            }
        }

        static Vehicle[] Join(int count) => Enumerable.Range(0, count).Select(i => i < LocalPlayers.MostPlayers ? TestScene.Join() : TestScene.JoinFromElsewhere(Object.FindAnyObjectByType<Derby>())).ToArray();

        static bool IsSeen(Camera view, Vector3 place)
        {
            var point = view.WorldToViewportPoint(place);
            return point.z > 0f && point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f;
        }

        static Vector3 Flat(Component thing) => Flat(thing.transform.position);

        static Vector3 Flat(Vector3 place) => new Vector3(place.x, 0f, place.z);
    }
}
