using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>What two Players on one PC see when each of them has a Half of the screen.</summary>
    public class SplitScreenTests
    {
        Track track;
        Race race;

        static Camera Left => SplitScreen.Views[0].Camera;
        static Camera Right => SplitScreen.Views[1].Camera;

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Only_two_Players_who_have_chosen_it_get_a_Half_each([Values(1, 2, 3, 4)] int count, [Values] bool isChosen)
        {
            yield return Load(new GameOptions { HasSplitScreen = isChosen });
            for (var i = 0; i < count; i++) TestScene.Join();
            yield return null;

            var isSplit = isChosen && count == 2;
            Assert.That(SplitScreen.Views.Count, Is.EqualTo(isSplit ? 2 : 1));
            Assert.That(Left, Is.EqualTo(Camera.main));
            Assert.That(Left.rect, Is.EqualTo(isSplit ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f)));
            if (isSplit) Assert.That(Right.rect, Is.EqualTo(new Rect(0.5f, 0f, 0.5f, 1f)));
            Assert.That(TestScene.IsShown(TestScene.Screen.Q("divider")), Is.EqualTo(isSplit));
            Assert.That(Object.FindObjectsByType<AudioListener>().Count(listener => listener.enabled), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Each_Half_follows_its_own_Player_and_shows_the_road_of_the_next_two_seconds()
        {
            yield return Load();
            var autopilots = new[] { 1f, 0.6f }.Select(pace => new Autopilot(TestScene.Join(), track.RacingLine, pace)).ToArray();
            var vehicles = Object.FindAnyObjectByType<LocalPlayers>().Vehicles;
            yield return null;
            var cameras = new[] { Left, Right };
            foreach (var camera in cameras) camera.aspect = 8f / 9f;
            TestScene.StartRace(race);

            var end = autopilots[0].Nearest + track.CentreLine.Count * 1.2f;
            for (var step = 0; autopilots[0].Nearest < end; step++)
            {
                Assert.That(step, Is.LessThan(60 * 60), "stuck");
                TestScene.Simulate(TestScene.DeltaTime, autopilots.Select((autopilot, i) => (vehicles[i], autopilot.Input())).ToArray());
                race.Step(TestScene.DeltaTime);
                for (var i = 0; i < cameras.Length; i++)
                {
                    cameras[i].GetComponent<SharedZoom>().Follow(TestScene.DeltaTime);
                    Assert.That(IsSeen(cameras[i], vehicles[i].transform.position), $"loses sight of Player {i} at {vehicles[i].transform.position}");
                    var metres = Mathf.Max(20, Mathf.RoundToInt(2f * vehicles[i].ForwardSpeed));
                    var seen = Enumerable.Range(autopilots[i].Nearest, metres).Count(point => IsSeen(cameras[i], track.CentreLine[point % track.CentreLine.Count]));
                    Assert.That(seen / (float)metres, Is.GreaterThan(0.9f), $"Player {i} at {vehicles[i].transform.position}");
                    Assert.That(cameras[i].transform.eulerAngles.x, Is.EqualTo(42f).Within(0.5f), "as flat as if the other one was close");
                }
            }
        }

        [UnityTest]
        public IEnumerator Fuel_position_and_Power_Up_are_in_the_Half_of_their_Player([Values] bool areSwapped)
        {
            yield return Load(new GameOptions { HasSplitScreen = true, AreHalvesSwapped = areSwapped });
            var vehicles = new[] { TestScene.Join(), TestScene.Join() };
            TestScene.StartRace(race);
            for (var i = 0; i < 4; i++) yield return null;

            var width = TestScene.Screen.layout.width;
            var rings = Object.FindObjectsByType<FuelRing>();
            for (var i = 0; i < vehicles.Length; i++)
            {
                var isLeft = i == 0 != areSwapped;
                var own = isLeft ? Left : Right;
                Assert.That(SplitScreen.ViewOf(vehicles[i]).Camera, Is.EqualTo(own));
                foreach (var shown in new[] { "place", "player" })
                {
                    var place = TestScene.Screen.Query(shown).ToList()[i].worldBound;
                    Assert.That(isLeft ? place.xMax : width - place.xMin, Is.LessThanOrEqualTo(width / 2f + 0.5f), shown);
                }
                var ring = rings.OrderBy(one => Vector3.Distance(one.transform.position, vehicles[i].transform.position)).First();
                AssertOnlyShownBy(own, ring.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Both_Halves_show_the_names_of_all_Players_who_are_in_their_picture()
        {
            yield return Load();
            var vehicles = new[] { TestScene.Join("Anna"), TestScene.Join("Maximilianos") };
            for (var i = 0; i < 4; i++) yield return null;
            var line = track.CentreLine;
            var farAway = Enumerable.Range(0, line.Count).OrderBy(i => Vector3.Distance(line[i], line[0])).Last();
            foreach (var isTogether in new[] { true, false })
            {
                TestScene.PlaceOnRoad(track, vehicles[0], 0f);
                TestScene.PlaceOnRoad(track, vehicles[1], isTogether ? 8f : farAway * track.Length / line.Count);
                foreach (var half in new[] { Left, Right }) for (var i = 0; i < 240; i++) half.GetComponent<SharedZoom>().Follow(TestScene.DeltaTime);
                for (var i = 0; i < 4; i++) yield return null;
                var width = TestScene.Screen.layout.width;
                var tags = TestScene.Screen.Query("name-tag").ToList().Where(tag => tag.visible).ToArray();
                var (left, right) = (tags.Where(tag => tag.worldBound.xMax <= width / 2f + 1f).Select(tag => tag.Q<Label>().text), tags.Where(tag => tag.worldBound.xMin >= width / 2f - 1f).Select(tag => tag.Q<Label>().text));
                Assert.That(left, Is.EquivalentTo(isTogether ? new[] { "Anna", "Maximilianos" } : new[] { "Anna" }));
                Assert.That(right, Is.EquivalentTo(isTogether ? new[] { "Anna", "Maximilianos" } : new[] { "Maximilianos" }));
            }
        }

        [UnityTest]
        public IEnumerator Only_whoever_has_missed_a_Checkpoint_sees_the_guide_to_it()
        {
            yield return Load();
            TestScene.Join();
            var second = TestScene.Join();
            TestScene.StartRace(race);
            foreach (var passed in new[] { 0, 1, 4 })
                foreach (var metres in new[] { -1f, 1f })
                {
                    var checkpoint = track.Checkpoints[passed];
                    // From above, so that it does not pass through others on the way.
                    if (metres < 0f) TestScene.Place(second, checkpoint.Position - checkpoint.Forward + Vector3.up * 50f, 0f);
                    race.Step(TestScene.DeltaTime);
                    TestScene.Place(second, checkpoint.Position + checkpoint.Forward * metres + Vector3.up * 0.75f, 0f);
                    race.Step(TestScene.DeltaTime);
                }
            Assert.That(race.ProgressOf(second).HasMissedCheckpoint, Is.True);
            for (var i = 0; i < 3; i++) yield return null;

            var guide = Object.FindObjectsByType<CheckpointGuide>().Single();
            foreach (var part in guide.GetComponentsInChildren<Renderer>()) AssertOnlyShownBy(Right, part.gameObject);
            Assert.That(Quaternion.Angle(guide.transform.Find("Sign").rotation, Right.transform.rotation), Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator Only_the_Half_of_the_winner_shows_the_finish_from_the_front()
        {
            yield return Load();
            race.Laps = 1;
            TestScene.Join();
            var winner = TestScene.Join();
            TestScene.StartRace(race);
            Time.captureDeltaTime = 0.05f;
            yield return null;

            var line = track.Checkpoints[0];
            var count = track.CentreLine.Count;
            for (var i = -1; i <= count - 22; i++)
            {
                TestScene.Place(winner, track.CentreLine[(i + count) % count] + Vector3.up * 0.75f, 0f);
                race.Step(0.0001f);
            }
            TestScene.Place(winner, line.Position - line.Forward * 22f + Vector3.up * 0.75f, Quaternion.LookRotation(line.Forward).eulerAngles.y);
            winner.GetComponent<Rigidbody>().linearVelocity = line.Forward * 20f;
            for (var i = 0; i < 100 && !race.ProgressOf(winner).HasFinished; i++) yield return Drive(winner);
            for (var i = 0; i < 4; i++) yield return Drive(winner);

            Assert.That(SplitScreen.IsFinishShown, Is.True);
            Assert.That(Vector3.Dot(Right.transform.forward, line.Forward), Is.LessThan(-0.9f), "from the front");
            Assert.That(IsSeen(Right, winner.transform.position), Is.True);
            foreach (var side in new[] { -1f, 1f })
                Assert.That(IsSeen(Right, line.Position + line.Right * (side * track.RoadWidth / 2f) + Vector3.up), Is.True, "both ends of the line");
            Assert.That(Left.GetComponent<FinishView>().IsShowing, Is.False);
        }

        [UnityTest]
        public IEnumerator Each_Player_is_heard_from_their_own_Half()
        {
            yield return Load();
            var vehicles = new[] { TestScene.Join(), TestScene.Join() };
            for (var i = 0; i < 3; i++) yield return null;
            var loudspeaker = Object.FindAnyObjectByType<Loudspeaker>();
            Assert.That(loudspeaker.Hear(vehicles[0], out var left), Is.EqualTo(1f).Within(0.01f));
            Assert.That(loudspeaker.Hear(vehicles[1], out var right), Is.EqualTo(1f).Within(0.01f));
            Assert.That(left, Is.LessThan(0f));
            Assert.That(right, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator The_whole_screen_is_there_again_for_the_ceremony()
        {
            yield return Load();
            TestScene.Join();
            TestScene.Join();
            yield return null;
            var right = Right;
            SplitScreen.Unite();
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(SplitScreen.Views.Count, Is.EqualTo(1));
            Assert.That(Camera.main.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
            Assert.That(right.isActiveAndEnabled, Is.False);
            Assert.That(TestScene.IsShown(TestScene.Screen.Q("divider")), Is.False);
            Assert.That(TestScene.Screen.Query("player").ToList().Count, Is.EqualTo(2));
        }

        IEnumerator Load(GameOptions options = null)
        {
            (options ?? new GameOptions { HasSplitScreen = true }).Save();
            yield return TestScene.Load("RaceCircuit", withRefuelling: true);
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
        }

        IEnumerator Drive(Vehicle vehicle)
        {
            TestScene.Simulate(Time.captureDeltaTime, (vehicle, new VehicleInput { Throttle = 1f }));
            race.Step(Time.captureDeltaTime);
            yield return null;
        }

        static void AssertOnlyShownBy(Camera own, GameObject thing)
        {
            foreach (var camera in new[] { Left, Right })
                Assert.That((camera.cullingMask & 1 << thing.layer) != 0, Is.EqualTo(camera == own), $"{thing.name} in {camera.name}");
        }

        static bool IsSeen(Camera view, Vector3 place)
        {
            var point = view.WorldToViewportPoint(place);
            return point.z > 0f && Mathf.Min(point.x, point.y) > 0f && Mathf.Max(point.x, point.y) < 1f;
        }
    }
}
