using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Everything around the field of the stadium, faster than real time.</summary>
    public class StadiumSettingTests
    {
        // m from the feet of a Spectator to their hands, when they jump with both arms up.
        const float Reach = 2.6f;

        readonly List<Sound> heard = new List<Sound>();
        Autoball autoball;
        Arena arena;
        Camera view;
        Spectators spectators;

        [UnitySetUp]
        public IEnumerator LoadStadium()
        {
            yield return TestScene.Load("Stadium", withObstacles: true);
            TestScene.LeaveOutPowerUpCrates();
            autoball = Object.FindAnyObjectByType<Autoball>();
            arena = autoball.Arena;
            view = Camera.main;
            view.aspect = 16f / 9f;
            spectators = Object.FindAnyObjectByType<Spectators>();
            autoball.enabled = false;
            Time.captureDeltaTime = 0.05f;
            heard.Clear();
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, _) => heard.Add(sound);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [Test]
        public void The_whole_field_and_both_Goals_fit_into_the_Full_Track_View([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            view.aspect = screenShape;
            var full = view.GetComponent<SharedZoom>().FullTrackView;
            view.transform.SetPositionAndRotation(full.position, full.rotation);
            var seen = arena.Outline.Concat(CornersOfGoal(-1)).Concat(CornersOfGoal(1)).Select(place => view.WorldToViewportPoint(place)).ToArray();
            TestContext.WriteLine($"from {seen.Min(point => point.x):P0} to {seen.Max(point => point.x):P0} across and from {seen.Min(point => point.y):P0} to {seen.Max(point => point.y):P0} up");
            Assert.That(seen, Has.All.Matches<Vector3>(IsInPicture));
        }

        [Test]
        public void Whoever_comes_close_to_a_Goal_sees_all_of_it([Values(-1, 1)] int side, [Values(-15f, 0f, 15f)] float beside)
        {
            var vehicle = TestScene.Join();
            TestScene.Place(vehicle, arena.MiddleOfGoal(side) + new Vector3(side * -15f, TestScene.RideHeight, beside), side * 90f);
            autoball.Ball.PlaceAt(vehicle.transform.position + new Vector3(side * -8f, 0f, 0f), 0f);
            for (var i = 0; i < 100; i++) view.GetComponent<SharedZoom>().Follow(0.05f);
            Assert.That(CornersOfGoal(side).Select(place => view.WorldToViewportPoint(place)), Has.All.Matches<Vector3>(IsInPicture));
        }

        [Test]
        public void There_is_nothing_on_the_field_that_a_Vehicle_could_run_into_apart_from_the_Ball()
        {
            var inTheWay = Object.FindObjectsByType<Collider>().Where(one => !one.isTrigger && arena.RoomAt(one.bounds.center) > 0f && one.bounds.max.y > 0.1f);
            Assert.That(inTheWay.Select(one => one.name), Is.EqualTo(new[] { autoball.Ball.name }));
        }

        [Test]
        public void The_grass_is_no_rough_ground()
        {
            var ground = Object.FindObjectsByType<TrackSurface>();
            Assert.That(ground, Is.Not.Empty);
            foreach (var place in arena.Outline.Append(arena.Middle).Append(arena.MiddleOfGoal(-1)).Append(arena.MiddleOfGoal(1)))
                Assert.That(ground.Any(one => one.IsRoughAt(place)), Is.False);
            Assert.That(Object.FindAnyObjectByType<WheelSounds>().GroundAt(arena.Middle), Is.EqualTo(WheelGround.Grass), "but it sounds like grass");
        }

        [Test]
        public void Spectators_stand_behind_the_boards_on_all_sides_and_not_in_a_Goal()
        {
            Assert.That(spectators.Places.Select(arena.RoomAt), Has.All.LessThan(-1f));
            Assert.That(spectators.Places, Has.None.Matches<Vector3>(place => Mathf.Abs(place.z - arena.Middle.z) < arena.Goals.x / 2f + 1f && Mathf.Abs(place.x - arena.Middle.x) < arena.Size.x / 2f + arena.Goals.z + 0.5f));
            var beside = arena.Size / 2f;
            foreach (var isThere in new System.Func<Vector3, bool>[] { place => place.x > beside.x, place => place.x < -beside.x, place => place.z > beside.y, place => place.z < -beside.y })
                Assert.That(spectators.Places.Count(place => isThere(place - arena.Middle)), Is.GreaterThan(100));
        }

        [Test]
        public void Neither_Spectators_nor_anything_around_them_ever_hide_the_field([Values(16f / 9f, 4f / 3f, 21f / 9f)] float screenShape)
        {
            view.aspect = screenShape;
            var around = GameObject.Find("Scenery").GetComponentsInChildren<Renderer>().SelectMany(part => CornersOf(part.bounds)).ToArray();
            Assert.That(around, Is.Not.Empty);
            foreach (var pose in PosesOfCamera())
            {
                view.transform.SetPositionAndRotation(pose.position, pose.rotation);
                foreach (var place in spectators.Places.Select(feet => feet + Vector3.up * Reach).Concat(around))
                {
                    var seen = view.WorldToViewportPoint(place);
                    if (seen.z <= 0f || seen.x is < 0f or > 1f || seen.y is < 0f or > 1f) continue;
                    // What lies behind it on the ground.
                    var way = place - pose.position;
                    var behind = pose.position + way * ((arena.Middle.y - pose.position.y) / way.y);
                    // The boards hide the last bit of the ground, but nothing that is on it.
                    Assert.That(arena.RoomAt(behind), Is.LessThan(0.2f), $"{place} hides {behind} from {pose.position}");
                    Assert.That(IsInGoal(behind), Is.False, $"{place} hides {behind} from {pose.position}");
                }
            }
        }

        [UnityTest]
        public IEnumerator A_Goal_is_celebrated_by_the_horn_the_Spectators_and_confetti_in_the_colour_of_the_Team([Values] Team team)
        {
            for (var i = 0; i < 2; i++) TestScene.Join();
            TestScene.StartRace(autoball);
            yield return null;
            yield return null;
            Assert.That(spectators.Cheering, Is.Zero, "nothing has happened yet");
            Assert.That(heard, Has.None.EqualTo(Sound.StadiumHorn).And.None.EqualTo(Sound.GoalRoar));

            var into = team == Team.Stripes ? 1 : -1;
            autoball.Ball.PlaceAt(arena.MiddleOfGoal(into) + Vector3.right * (into * 2.3f), 0f);
            autoball.Step(TestScene.DeltaTime);
            autoball.Step(TestScene.DeltaTime);
            Assert.That(autoball.Game.GoalsOf(team), Is.EqualTo(1));
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(heard.Count(sound => sound == Sound.StadiumHorn), Is.EqualTo(1));
            Assert.That(heard.Count(sound => sound == Sound.GoalRoar), Is.EqualTo(1));
            Assert.That(spectators.Cheering, Is.GreaterThan(0.9f));

            var confetti = Object.FindAnyObjectByType<FinishConfetti>().GetComponent<ParticleSystem>();
            var pieces = new ParticleSystem.Particle[confetti.main.maxParticles];
            var count = confetti.GetParticles(pieces);
            Assert.That(count, Is.GreaterThan(200));
            Assert.That(pieces.Take(count).Select(piece => (piece.position.x - arena.Middle.x) * into), Has.All.GreaterThan(arena.Size.x / 4f), "at that Goal");
            var orange = pieces.Take(count).Count(piece => piece.startColor.r > piece.startColor.b + 100 && piece.startColor.g < 180);
            var blue = pieces.Take(count).Count(piece => piece.startColor.b > piece.startColor.r + 100);
            Assert.That(team == Team.Stripes ? orange : blue, Is.GreaterThan(count / 2));
            Assert.That(team == Team.Stripes ? blue : orange, Is.Zero);

            for (var seconds = 0f; seconds < 6f; seconds += Time.captureDeltaTime) yield return null;
            Assert.That(spectators.Cheering, Is.Zero, "it is over");
            Assert.That(heard.Count(sound => sound == Sound.StadiumHorn), Is.EqualTo(1), "only once");
        }

        [UnityTest]
        public IEnumerator Whoever_comes_later_does_not_celebrate_the_Goals_before()
        {
            autoball.Accept(new AutoballGame { Stage = AutoballStage.Playing, SecondsPlayed = 60f, GoalsOfStripes = 1, GoalsOfDots = 2 });
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(heard, Has.None.EqualTo(Sound.StadiumHorn).And.None.EqualTo(Sound.GoalRoar));
            Assert.That(spectators.Cheering, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Spectators_cheer_a_little_at_a_Crash_and_not_at_all_at_a_Bump()
        {
            var (vehicle, other) = (TestScene.Join(), TestScene.Join());
            TestScene.StartRace(autoball);
            yield return null;
            yield return null;
            yield return RunIntoEachOther(vehicle, other, speed: 7f);
            Assert.That(vehicle.GetComponent<BumpCounter>().BumpsSeenHere, Is.GreaterThan(0));
            Assert.That(spectators.Cheering, Is.Zero);

            yield return RunIntoEachOther(vehicle, other, speed: 20f);
            Assert.That(vehicle.GetComponent<Ejection>().State.IsDriverOut, Is.True);
            Assert.That(spectators.Cheering, Is.InRange(0.2f, 0.7f));
            Assert.That(heard, Has.Some.EqualTo(Sound.Cheer).And.None.EqualTo(Sound.LoudCheer).And.None.EqualTo(Sound.GoalRoar));
        }

        [Test]
        public void In_the_rain_there_are_Puddles_that_are_the_same_for_both_Teams_and_nobody_starts_in_one()
        {
            Assert.That(arena.Puddles, Is.Empty);
            arena.Weather = Weather.Rain;
            Assert.That(arena.Puddles.Count, Is.InRange(3, 5));
            var middles = arena.Puddles.Select(puddle => arena.MiddleOf(puddle).position - arena.Middle).ToArray();
            foreach (var middle in middles) Assert.That(middles.Min(other => Vector3.Distance(other, -middle)), Is.LessThan(0.1f), "opposite of each there is another one");
            foreach (var puddle in arena.Puddles)
                Assert.That(Enumerable.Range(0, 16).Select(i => arena.RoomAt(arena.PointIn(puddle, i * Mathf.PI / 8f, 1f))), Is.All.GreaterThan(4f), "room to drive past");
            for (var i = 0; i < 6; i++)
            {
                var vehicle = TestScene.Join();
                Assert.That(Enumerable.Range(0, 4).Any(wheel => arena.IsWet(vehicle.transform.TransformPoint(vehicle.WheelContactPoint(wheel)))), Is.False);
            }
            Assert.That(arena.IsWet(arena.Middle), Is.False, "the Ball starts there");
        }

        /// <summary>As flat, as low and as far to every side as it gets while it follows somebody, and the Full Track View.</summary>
        IEnumerable<Pose> PosesOfCamera()
        {
            var zoom = view.GetComponent<SharedZoom>();
            yield return zoom.FullTrackView;
            var vehicle = TestScene.Join();
            foreach (var x in new[] { -1f, -0.5f, 0f, 0.5f, 1f })
                foreach (var z in new[] { -1f, 0f, 1f })
                {
                    var place = arena.Inside(arena.Middle + new Vector3(x * arena.Size.x, 0f, z * arena.Size.y) / 2f, 3f);
                    TestScene.Place(vehicle, place + Vector3.up * TestScene.RideHeight, 0f);
                    // Next to it, so that the picture is as small as possible.
                    autoball.Ball.PlaceAt(arena.Inside(place + new Vector3(-x, 0f, -z) * 5f, 3f), 0f);
                    for (var i = 0; i < 200; i++) zoom.Follow(0.05f);
                    yield return new Pose(view.transform.position, view.transform.rotation);
                }
        }

        IEnumerable<Vector3> CornersOfGoal(int side) =>
            from post in new[] { -0.5f, 0.5f }
            from back in new[] { 0f, 1f }
            from up in new[] { 0f, 1f }
            select arena.MiddleOfGoal(side) + new Vector3(side * back * arena.Goals.z, up * arena.Goals.y, post * arena.Goals.x);

        /// <summary>With a little room to its edge.</summary>
        static bool IsInPicture(Vector3 seen) => seen.z > 0f && seen.x is > 0.02f and < 0.98f && seen.y is > 0.02f and < 0.98f;

        bool IsInGoal(Vector3 place) => arena.GoalAround(place, 0f) != 0;

        static IEnumerable<Vector3> CornersOf(Bounds bounds) =>
            from x in new[] { -1f, 1f } from y in new[] { -1f, 1f } from z in new[] { -1f, 1f } select bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));

        /// <summary>Head on, away from the Ball, each at this speed.</summary>
        IEnumerator RunIntoEachOther(Vehicle vehicle, Vehicle other, float speed)
        {
            foreach (var (one, side, heading) in new[] { (vehicle, Vector3.back, 0f), (other, Vector3.forward, 180f) })
            {
                TestScene.Place(one, arena.Middle + Vector3.right * 15f + side * 5f + Vector3.up * TestScene.RideHeight, heading);
                one.GetComponent<Rigidbody>().linearVelocity = side * -speed;
            }
            for (var i = 0; i < 12; i++)
            {
                TestScene.Simulate(Time.captureDeltaTime, (vehicle, default), (other, default));
                yield return null;
            }
        }
    }
}
