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
    /// <summary>What the only Player on a PC sees who has chosen the Chase View.</summary>
    public class ChaseViewTests
    {
        static readonly string[] Tracks = { "RaceCircuit", "City", "Forest", "Mountains", "Beach", "Desert", "PirateHarbour" };

        Track track;
        Race race;
        Camera view;
        SharedZoom zoom;
        ChaseView chase;

        IEnumerator Load(string scene = "RaceCircuit", bool withObstacles = false)
        {
            new GameOptions { HasChaseView = true }.Save();
            yield return TestScene.Load(scene, withObstacles);
            TestScene.LeaveOutPowerUpCrates();
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
            view = Camera.main;
            view.aspect = 16f / 9f;
            zoom = view.GetComponent<SharedZoom>();
            chase = view.GetComponent<ChaseView>();
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Shows_the_Vehicle_and_the_road_ahead_all_around_every_Track([ValueSource(nameof(Tracks))] string scene)
        {
            yield return Load(scene, withObstacles: true);
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>()) obstacle.gameObject.SetActive(false);
            var vehicle = TestScene.Join();
            var autopilot = new Autopilot(vehicle, track.RacingLine);
            TestScene.StartRace(race);
            var scenery = LookAtScenery();
            var (secondsHidden, longest, fastest, lowest) = (0f, 0f, 0f, float.PositiveInfinity);
            var facing = Quaternion.identity;
            var end = autopilot.Nearest + track.CentreLine.Count;
            for (var step = 0; autopilot.Nearest < end; step++)
            {
                Assert.That(step, Is.LessThan(60 * 90), "stuck");
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, autopilot.Input()));
                race.Step(TestScene.DeltaTime);
                Follow();
                var where = $"at {vehicle.transform.position}";
                Assert.That(IsSeen(vehicle.transform.position), $"loses sight of the Vehicle {where}");
                Assert.That(IsSeen(track.CentreLine[(track.NearestPoint(vehicle.transform.position, null) + 12) % track.CentreLine.Count]), $"does not show the road {where}");
                if (step > 0) fastest = Mathf.Max(fastest, Quaternion.Angle(facing, view.transform.rotation) / TestScene.DeltaTime);
                facing = view.transform.rotation;
                var eye = view.transform.position;
                secondsHidden = IsHidden(scenery, vehicle.transform.position + Vector3.up, eye) ? secondsHidden + TestScene.DeltaTime : 0f;
                longest = Mathf.Max(longest, secondsHidden);
                lowest = Mathf.Min(lowest, eye.y - vehicle.transform.position.y);
            }
            TestContext.WriteLine($"hidden for up to {longest:F2} s, turns with up to {fastest:F0} degrees/s, at least {lowest:F1} m above");
            Assert.That(longest, Is.LessThan(0.3f), "nothing is in between for longer than a moment");
            Assert.That(fastest, Is.LessThan(200f), "never jumps");
            Assert.That(lowest, Is.GreaterThan(1.8f), "looks over the Vehicle");
        }

        [UnityTest]
        public IEnumerator Shows_the_road_over_every_Vehicle_Model()
        {
            yield return Load();
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, 20f);
            foreach (var model in TestScene.VehicleModels)
            {
                vehicle.Model = TestScene.ModelNamed(model);
                yield return null;
                Follow();
                var highest = vehicle.GetComponentsInChildren<MeshRenderer>().Where(part => part.enabled).SelectMany(part => Corners(part.bounds)).Max(corner => view.WorldToViewportPoint(corner).y);
                Assert.That(highest, Is.LessThan(view.WorldToViewportPoint(track.PointBeside(20 + 35, 0f)).y), model);
            }
        }

        [UnityTest]
        public IEnumerator Stays_calm_while_the_Vehicle_spins_and_gets_behind_it_afterwards()
        {
            yield return Load();
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, 20f);
            for (var i = 0; i < 60; i++) Follow();
            var before = view.transform.rotation;
            for (var i = 1; i <= 75; i++)
            {
                TestScene.PlaceOnRoad(track, vehicle, 20f, turnedBy: 540f * i / 75f);
                Follow();
                Assert.That(Quaternion.Angle(before, view.transform.rotation), Is.LessThan(15f));
            }
            for (var i = 0; i < 180; i++) Follow();
            AssertBehind(vehicle);
        }

        [UnityTest]
        public IEnumerator Stays_behind_a_Vehicle_that_reverses()
        {
            yield return Load();
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            TestScene.PlaceOnRoad(track, vehicle, 40f);
            for (var i = 0; i < 90; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (vehicle, new VehicleInput { Throttle = -1f }));
                Follow();
                AssertBehind(vehicle);
            }
            Assert.That(vehicle.ForwardSpeed, Is.LessThan(-3f));
        }

        [UnityTest]
        public IEnumerator Is_right_behind_the_Vehicle_at_once_after_a_Reset()
        {
            yield return Load();
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, 20f);
            Follow();
            TestScene.PlaceOnRoad(track, vehicle, 120f);
            Follow();
            AssertBehind(vehicle);
            Assert.That(Vector3.Distance(view.transform.position, vehicle.transform.position), Is.LessThan(12f));
        }

        [UnityTest]
        public IEnumerator Is_right_behind_it_at_once_after_a_Reset_on_the_spot_that_turns_it_round()
        {
            yield return Load();
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, 20f);
            vehicle.transform.Rotate(0f, 180f, 0f);
            for (var i = 0; i < 90; i++) Follow();
            AssertBehind(vehicle);
            TestScene.PlaceOnRoad(track, vehicle, 21f);
            Follow();
            AssertBehind(vehicle);
        }

        [UnityTest]
        public IEnumerator Is_behind_it_as_soon_as_it_gets_there_after_a_Swap_with_somebody_who_drives_the_other_way()
        {
            yield return Load();
            var own = TestScene.Join();
            var other = TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            TestScene.PlaceOnRoad(track, own, 5f);
            race.Step(TestScene.DeltaTime);
            TestScene.PlaceOnRoad(track, other, 40f);
            race.Step(TestScene.DeltaTime);
            other.transform.Rotate(0f, 180f, 0f);
            Follow();
            own.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            var before = own.transform.forward;
            var seconds = 0f;
            var fastest = 0f;
            for (var i = 0; seconds < 0.7f; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (own, new VehicleInput { UsePowerUp = i == 30 }), (other, default));
                race.Step(TestScene.DeltaTime);
                var turn = view.transform.rotation;
                Follow();
                fastest = Mathf.Max(fastest, Quaternion.Angle(turn, view.transform.rotation));
                if (own.GetComponent<PowerUps>().State.Swaps > 0) seconds += TestScene.DeltaTime;
                Assert.That(i, Is.LessThan(300), "never changes places");
            }
            Assert.That(Vector3.Angle(before, own.transform.forward), Is.GreaterThan(120f));
            AssertBehind(own);
            Assert.That(fastest, Is.LessThan(20f), "never jumps");
        }

        [UnityTest]
        public IEnumerator Glides_to_the_other_place_after_a_Swap()
        {
            yield return Load();
            var own = TestScene.Join();
            var other = TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            TestScene.PlaceOnRoad(track, own, 5f);
            race.Step(TestScene.DeltaTime);
            TestScene.PlaceOnRoad(track, other, 40f);
            race.Step(TestScene.DeltaTime);
            Follow();
            var farthest = 0f;
            var travelled = 0f;
            own.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            for (var i = 0; i < 120; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (own, new VehicleInput { UsePowerUp = i == 30 }), (other, default));
                race.Step(TestScene.DeltaTime);
                var before = view.transform.position;
                Follow();
                farthest = Mathf.Max(farthest, Vector3.Distance(before, view.transform.position));
                travelled += Vector3.Distance(before, view.transform.position);
            }
            Assert.That(own.GetComponent<PowerUps>().State.Swaps, Is.EqualTo(1));
            Assert.That(travelled, Is.GreaterThan(25f));
            Assert.That(farthest, Is.LessThan(4f), "never jumps");
            AssertBehind(own);
        }

        [UnityTest]
        public IEnumerator Moves_closer_if_something_is_in_between_and_glides_back()
        {
            yield return Load();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var vehicle = TestScene.Join();
            TestScene.PlaceOnRoad(track, vehicle, 40f);
            wall.transform.SetPositionAndRotation(track.PointBeside(35, 0f), Quaternion.LookRotation(track.ForwardAt(35)));
            wall.transform.localScale = new Vector3(20f, 20f, 0.5f);
            wall.GetComponent<Collider>().enabled = false;
            Follow();
            Assert.That(Vector3.Distance(view.transform.position, vehicle.transform.position), Is.LessThan(7f));
            Assert.That(IsSeen(vehicle.transform.position));

            var distances = new List<float>();
            for (var metres = 40f; metres < 60f; metres += 0.25f)
            {
                TestScene.PlaceOnRoad(track, vehicle, metres);
                Follow();
                distances.Add(Vector3.Distance(view.transform.position, vehicle.transform.position));
            }
            Assert.That(distances.Last(), Is.GreaterThan(9f));
            Assert.That(distances.Zip(distances.Skip(1), (before, after) => after - before).Max(), Is.LessThan(0.6f));
        }

        [UnityTest]
        public IEnumerator The_Shared_Zoom_takes_over_from_whoever_is_out_of_a_Knockout()
        {
            yield return Load();
            race.IsKnockout = true;
            var own = TestScene.Join();
            var others = new[] { TestScene.JoinFromElsewhere(race), TestScene.JoinFromElsewhere(race) };
            TestScene.StartRace(race);
            Follow();
            Assert.That(ChaseView.Followed, Is.SameAs(own));
            TestScene.PlaceOnRoad(track, own, 40f);
            TestScene.DriveLap(race, others);
            Assert.That(own.IsOut, Is.True);
            Follow();
            var driver = own.GetComponent<EjectorSeat>();
            for (var i = 0; i < 60 * 5; i++)
            {
                race.Step(TestScene.DeltaTime);
                TestScene.Simulate(TestScene.DeltaTime, others.Append(own).Select(vehicle => (vehicle, default(VehicleInput))).ToArray());
                Follow();
                // Flies 12 m high in the first 1.1 s.
                var seconds = own.SecondsOut.Value;
                if (driver.IsFlying) Assert.That(IsSeen(own.transform.position + Vector3.up * (12f * (1f - Mathf.Pow(1f - Mathf.Clamp01(seconds / 1.1f), 2f)))), $"loses sight of the Driver after {seconds:F2} s");
            }
            AssertIsSharedZoom();
        }

        [UnityTest]
        public IEnumerator The_Shared_Zoom_stays_for_several_Players_and_for_whoever_has_chosen_it([Values(1, 2)] int count)
        {
            yield return Load();
            if (count == 1)
            {
                new GameOptions { HasSplitScreen = true }.Save();
                yield return TestScene.Load("RaceCircuit");
                view = Camera.main;
                (zoom, chase) = (view.GetComponent<SharedZoom>(), view.GetComponent<ChaseView>());
            }
            for (var i = 0; i < count; i++) TestScene.Join();
            for (var i = 0; i < 5; i++) Follow();
            AssertIsSharedZoom();
        }

        [UnityTest]
        public IEnumerator Has_a_sky_and_a_wide_view_which_the_view_of_the_finish_does_without()
        {
            yield return Load();
            var usual = view.fieldOfView;
            race.Laps = 1;
            var vehicle = TestScene.Join();
            TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            Time.captureDeltaTime = 0.05f;
            yield return null;
            Assert.That(view.clearFlags, Is.EqualTo(CameraClearFlags.Skybox));
            Assert.That(view.fieldOfView, Is.GreaterThan(usual + 10f));

            TestScene.Drive(race, vehicle, -2, track.CentreLine.Count - 22);
            TestScene.PlaceOnRoad(track, vehicle, track.CentreLine.Count - 22f);
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * 22f;
            for (var i = 0; i < 24; i++)
            {
                TestScene.Simulate(Time.captureDeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));
                race.Step(Time.captureDeltaTime);
                yield return null;
            }
            Assert.That(race.ProgressOf(vehicle).HasFinished, Is.True);
            Assert.That(view.GetComponent<FinishView>().IsShowing, Is.True);
            Assert.That(view.fieldOfView, Is.EqualTo(usual).Within(3f));
            Assert.That(IsSeen(vehicle.transform.position));
        }

        [UnityTest]
        public IEnumerator The_view_of_the_finish_never_turns_round_in_the_middle_of_its_way()
        {
            yield return Load();
            race.Laps = 1;
            var vehicle = TestScene.Join();
            TestScene.JoinFromElsewhere(race);
            TestScene.StartRace(race);
            Follow();
            TestScene.Drive(race, vehicle, -2, track.CentreLine.Count - 22);
            TestScene.PlaceOnRoad(track, vehicle, track.CentreLine.Count - 22f);
            var body = vehicle.GetComponent<Rigidbody>();
            var (place, straight) = (vehicle.transform.position, Quaternion.LookRotation(track.Checkpoints[0].Forward));
            body.linearVelocity = vehicle.transform.forward * 22f;
            for (var i = 0; i < 60; i++) Follow();
            var finish = view.GetComponent<FinishView>();
            var (before, fastest) = (view.transform.rotation, 0f);
            for (var i = 0; i < 40; i++)
            {
                // Steers a little to the left and to the right of the straight way.
                vehicle.transform.SetPositionAndRotation(place, straight * Quaternion.Euler(0f, 15f * Mathf.Sin(i * 0.15f), 0f));
                Physics.SyncTransforms();
                Follow();
                finish.Follow(TestScene.DeltaTime);
                fastest = Mathf.Max(fastest, Quaternion.Angle(before, view.transform.rotation));
                before = view.transform.rotation;
            }
            Assert.That(finish.IsShowing, Is.True);
            Assert.That(fastest, Is.LessThan(25f));
        }

        [UnityTest]
        public IEnumerator Only_others_who_are_close_have_a_name_above_their_Vehicle()
        {
            yield return Load();
            var own = TestScene.Join("Anna");
            var others = new[] { "Ben", "Cleo" }.Select(name => TestScene.JoinFromElsewhere(race, name: name)).ToArray();
            TestScene.PlaceOnRoad(track, own, 5f);
            TestScene.PlaceOnRoad(track, others[0], 30f);
            TestScene.PlaceOnRoad(track, others[1], FarthestFrom(own));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(TestScene.Screen.Query<VisualElement>(className: "name-tag").Where(tag => tag.resolvedStyle.visibility == Visibility.Visible).ToList().Select(tag => tag.Q<Label>().text), Is.EqualTo(new[] { "Ben" }));
        }

        [UnityTest]
        public IEnumerator Whoever_is_right_behind_is_heard_and_whoever_is_far_ahead_hardly_is()
        {
            yield return Load();
            var own = TestScene.Join();
            var other = TestScene.JoinFromElsewhere(race);
            TestScene.PlaceOnRoad(track, own, 40f);
            Follow();
            var loudspeaker = Object.FindAnyObjectByType<Loudspeaker>();
            TestScene.PlaceOnRoad(track, other, 26f);
            var behind = loudspeaker.Hear(other, out _);
            TestScene.PlaceOnRoad(track, other, FarthestFrom(own));
            Assert.That(behind, Is.GreaterThan(3f * loudspeaker.Hear(other, out _)));
            Assert.That(behind, Is.GreaterThan(0.3f));
        }

        /// <returns>m along the road.</returns>
        float FarthestFrom(Vehicle vehicle) => Enumerable.Range(0, track.CentreLine.Count).OrderByDescending(point => Vector3.Distance(track.CentreLine[point], vehicle.transform.position)).First();

        /// <summary>A frame without everything else.</summary>
        void Follow()
        {
            zoom.Follow(TestScene.DeltaTime);
            chase.Follow(TestScene.DeltaTime);
        }

        void AssertBehind(Vehicle vehicle)
        {
            var away = Vector3.ProjectOnPlane(vehicle.transform.position - view.transform.position, Vector3.up);
            Assert.That(Vector3.Angle(away, Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up)), Is.LessThan(15f));
            Assert.That(IsSeen(vehicle.transform.position));
        }

        void AssertIsSharedZoom()
        {
            Assert.That(ChaseView.IsShown, Is.False);
            Assert.That(view.clearFlags, Is.EqualTo(CameraClearFlags.SolidColor));
            Assert.That(view.nearClipPlane, Is.EqualTo(10f));
            var (place, turn) = (view.transform.position, view.transform.rotation);
            zoom.Follow(0f);
            Assert.That(Vector3.Distance(place, view.transform.position), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(turn, view.transform.rotation), Is.LessThan(0.1f));
            Assert.That(view.fieldOfView, Is.EqualTo(zoom.FieldOfView));
        }

        bool IsSeen(Vector3 place)
        {
            var point = view.WorldToViewportPoint(place);
            return point.z > 0f && Mathf.Min(point.x, point.y) > 0f && Mathf.Max(point.x, point.y) < 1f;
        }

        static IEnumerable<Vector3> Corners(Bounds bounds) =>
            Enumerable.Range(0, 8).Select(corner => bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1)));

        /// <summary>Everything that can be seen beside the road, down to the last triangle.</summary>
        static List<MeshCollider> LookAtScenery()
        {
            var all = new List<MeshCollider>();
            foreach (var root in new[] { "Scenery", "Track" }.Select(GameObject.Find).Where(found => found))
                foreach (var shown in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!shown.enabled || !shown.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable || filter.sharedMesh.vertexCount == 0) continue;
                    if (shown.sharedMaterials.All(material => !material || material.renderQueue >= 3000)) continue;
                    // On a layer of its own, where nobody collides with it.
                    var copy = new GameObject(shown.name) { layer = 2 };
                    copy.transform.SetPositionAndRotation(shown.transform.position, shown.transform.rotation);
                    copy.transform.localScale = shown.transform.lossyScale;
                    var collider = copy.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    collider.excludeLayers = ~0;
                    all.Add(collider);
                }
            Assert.That(all, Is.Not.Empty);
            return all;
        }

        static bool IsHidden(List<MeshCollider> scenery, Vector3 driver, Vector3 eye)
        {
            var way = driver - eye;
            var ray = new Ray(eye, way);
            return scenery.Any(thing => thing.bounds.IntersectRay(ray, out var metres) && metres < way.magnitude && thing.Raycast(ray, out _, way.magnitude));
        }
    }
}
