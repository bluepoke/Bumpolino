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
    /// <summary>How the Players see in Autoball who belongs together, where the Ball is and who has scored.</summary>
    public class TeamDisplayTests
    {
        Autoball autoball;
        List<Vehicle> vehicles;

        [TearDown]
        public void Restore()
        {
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Every_Vehicle_has_a_ring_and_a_pennant_of_its_Team_that_can_be_seen_from_afar()
        {
            yield return Load(4);
            var view = Camera.main;
            view.aspect = 16f / 9f;
            view.GetComponent<SharedZoom>().enabled = false;
            var whole = view.GetComponent<SharedZoom>().FullTrackView;
            view.transform.SetPositionAndRotation(whole.position, whole.rotation);
            yield return null;
            yield return null;
            var patterns = vehicles.ToDictionary(vehicle => vehicle, vehicle => SignsAt(vehicle).Select(sign => sign.sharedMaterial).Distinct().Single());
            foreach (var vehicle in vehicles)
            {
                Assert.That(SignsAt(vehicle).Count(), Is.EqualTo(3), "ring, pole and pennant");
                Assert.That(patterns[vehicle] == patterns[vehicles[0]], Is.EqualTo(autoball.TeamOf(vehicle) == autoball.TeamOf(vehicles[0])));
                var pennant = SignsAt(vehicle).Single(sign => sign.name == "Pennant").bounds;
                Assert.That(view.WorldToViewportPoint(pennant.max).x - view.WorldToViewportPoint(pennant.min).x, Is.GreaterThan(0.02f), "of the width of the screen");
            }
            Assert.That(patterns.Values.Distinct().Select(pattern => pattern.GetFloat("_IsDotted")), Is.EquivalentTo(new[] { 0f, 1f }), "not only another colour");
        }

        [UnityTest]
        public IEnumerator The_name_of_a_Player_does_not_cover_their_pennant()
        {
            yield return Load(1);
            var anna = TestScene.Join("Anna");
            TestScene.WaitForGreen(autoball);
            for (var i = 0; i < 5; i++) yield return null;
            var name = TestScene.Screen.Q("name-tag");
            Assert.That(TestScene.IsShown(name), Is.True);
            var pennant = SignsAt(anna).Single(sign => sign.name == "Pennant").bounds;
            var top = 1f - Camera.main.WorldToViewportPoint(pennant.center + Vector3.up * pennant.extents.y).y;
            Assert.That(name.worldBound.yMax / TestScene.Screen.worldBound.height, Is.LessThan(top));
        }

        [UnityTest]
        public IEnumerator Every_Player_sees_their_Team_the_Goals_of_both_and_the_time_left()
        {
            yield return Load(2);
            TestScene.WaitForGreen(autoball);
            autoball.Accept(new AutoballGame { SecondsPlayed = 60f, GoalsOfStripes = 2, GoalsOfDots = 1 });
            autoball.Accept(vehicles[0], new AutoballScore { Team = Team.Stripes, Goals = 2 });
            for (var seconds = 0f; seconds < 2f; seconds += TestScene.DeltaTime) autoball.Step(TestScene.DeltaTime);
            yield return null;
            Assert.That(TestScene.Shown("clock"), Is.EqualTo("Stripes 2 : 1 Dots\n1:58"));
            Assert.That(PennantsIn("scoreboard"), Is.EqualTo(new[] { "stripes", "dots" }), "on the side where the Goals stand");
            Assert.That(PennantsIn("player"), Is.EqualTo(new[] { "stripes", "dots" }));
            Assert.That(TestScene.AllShown("lap"), Is.EqualTo(new[] { "Goals: 2", "Goals: 0" }));
        }

        [UnityTest]
        public IEnumerator The_results_name_all_Goals_of_a_Team_and_give_no_places()
        {
            new GameOptions { HasHighlights = false }.Save();
            yield return Load(4);
            TestScene.WaitForGreen(autoball);
            autoball.Accept(vehicles[1], new AutoballScore { Team = Team.Dots, Goals = 1, OwnGoals = 2 });
            autoball.Accept(vehicles[2], new AutoballScore { Team = Team.Stripes, Goals = 1 });
            autoball.Accept(new AutoballGame { SecondsPlayed = AutoballRules.SecondsOfGame - 1.5f * TestScene.DeltaTime, GoalsOfStripes = 3, GoalsOfDots = 1 });
            autoball.Step(TestScene.DeltaTime);
            autoball.Step(TestScene.DeltaTime);
            Assert.That(autoball.Clock.Phase, Is.EqualTo(RacePhase.Over));
            yield return null;
            yield return null;
            Assert.That(TestScene.AllShown("heading"), Is.EqualTo(new[] { "Stripes win!" }));
            Assert.That(TestScene.AllShown("team-name").Zip(TestScene.AllShown("team-goals"), (name, goals) => $"{name} {goals}"), Is.EqualTo(new[] { "Stripes 3", "Dots 1" }), "the winner first");
            Assert.That(TestScene.Results(), Is.EqualTo(new[] { "Player 3, Goals: 1", "Player 1, Goals: 0", "Player 2, Goals: 1, Own Goals: 2", "Player 4, Goals: 0" }));
            Assert.That(TestScene.Screen.Query<Label>(className: "given-goals").ToList().Select(label => label.text), Is.EqualTo(new[] { "Own Goals by Dots: 2" }));
            Assert.That(PennantsIn("team-plate"), Is.EqualTo(new[] { "stripes", "dots" }));
            Assert.That(PennantsIn("scoreboard"), Is.Empty, "the Goals are in the results now");
        }

        [UnityTest]
        public IEnumerator Whoever_does_not_see_the_Ball_in_their_Half_sees_an_arrow_to_it()
        {
            new GameOptions { HasSplitScreen = true }.Save();
            yield return Load(2);
            Assert.That(SplitScreen.Views.Count, Is.EqualTo(2));
            TestScene.StartRace(autoball);
            var middle = autoball.Arena.Middle;
            var up = Vector3.up * TestScene.RideHeight;
            TestScene.Place(vehicles[0], middle + Vector3.left * 30f + up, 90f);
            TestScene.Place(vehicles[1], middle + Vector3.right * 24f + up, 90f);
            autoball.Ball.PlaceAt(middle + Vector3.right * 30f, 0f);
            yield return Look();
            Assert.That(TestScene.IsShown(Arrows[0]), Is.True);
            Assert.That(TestScene.IsShown(Arrows[1]), Is.False, "it is in the picture there");
            Assert.That(Arrows[0].resolvedStyle.rotate.angle.ToDegrees(), Is.EqualTo(0f).Within(20f), "to the right");
            var place = Arrows[0].worldBound.center;
            var width = TestScene.Screen.worldBound.width;
            Assert.That(place.x, Is.InRange(0.4f * width, 0.5f * width), "at the edge of the own Half");

            TestScene.Place(vehicles[1], middle + Vector3.right * 20f + up, 90f);
            autoball.Ball.PlaceAt(middle + Vector3.left * 30f, 0f);
            yield return Look();
            Assert.That(TestScene.IsShown(Arrows[0]), Is.False);
            Assert.That(TestScene.IsShown(Arrows[1]), Is.True);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Arrows[1].resolvedStyle.rotate.angle.ToDegrees(), 180f)), Is.LessThan(20f), "to the left");
            Assert.That(Arrows[1].worldBound.center.x, Is.InRange(0.5f * width, 0.6f * width));
        }

        static List<VisualElement> Arrows => TestScene.Screen.Query("ball-arrow").ToList();

        /// <summary>Until both cameras are there and everything has its place.</summary>
        static IEnumerator Look()
        {
            for (var i = 0; i < 300; i++) foreach (var view in SplitScreen.Views) view.Camera.GetComponent<SharedZoom>().Follow(TestScene.DeltaTime);
            for (var i = 0; i < 4; i++) yield return null;
        }

        IEnumerator Load(int players)
        {
            yield return TestScene.Load("Stadium");
            autoball = Object.FindAnyObjectByType<Autoball>();
            vehicles = Enumerable.Range(0, players).Select(_ => TestScene.Join()).ToList();
            yield return null;
            yield return null;
        }

        static string[] PennantsIn(string kind) =>
            TestScene.Screen.Query(kind).ToList().SelectMany(plate => plate.Query("team").Where(TestScene.IsShown).ToList()).Select(pennant => pennant.ClassListContains("dots") ? "dots" : "stripes").ToArray();

        /// <summary>What belongs to the Team around a Vehicle.</summary>
        static IEnumerable<Renderer> SignsAt(Vehicle vehicle) =>
            Object.FindAnyObjectByType<TeamRings>().GetComponentsInChildren<Renderer>().Where(sign => Vector3.Distance(sign.transform.position, vehicle.transform.position) < 5.5f);
    }
}
