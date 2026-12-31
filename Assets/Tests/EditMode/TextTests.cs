using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bumpolino.Tests
{
    /// <summary>The languages of the game.</summary>
    public class TextTests
    {
        static readonly string[] Languages = { "English", "German" };

        [Test]
        public void The_game_speaks_English_and_German() => Assert.That(Texts.Languages, Is.EqualTo(Languages));

        [Test]
        public void Every_text_exists_in_every_language_with_the_same_values()
        {
            var english = TextsIn("English");
            foreach (var other in Languages.Select(TextsIn))
            {
                Assert.That(other.Keys, Is.EquivalentTo(english.Keys));
                foreach (var key in english.Keys)
                {
                    Assert.That(other[key], Is.Not.Empty, key);
                    Assert.That(ValuesOf(other[key]), Is.EquivalentTo(ValuesOf(english[key])), key);
                }
            }
        }

        [Test]
        public void Every_text_that_the_code_names_exists()
        {
            var asked = Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), "\"((?:menu|race|derby|autoball|knockout|cup|help|title|award|highlights)\\.[a-z-]+|player|bot|language)\"").Select(match => match.Groups[1].Value)).Distinct().ToArray();
            Assert.That(asked, Is.Not.Empty);
            Assert.That(asked, Is.SubsetOf(TextsIn("English").Keys));
        }

        [Test]
        public void Every_Vehicle_has_a_name_and_a_description_and_every_Track_and_Arena_a_name()
        {
            var models = AssetDatabase.LoadAssetAtPath<Simulation.VehicleModels>("Assets/Vehicles/Vehicle Models.asset").All.SelectMany(model => new[] { $"vehicle.{model.name}", $"vehicle.{model.name}.about" });
            var known = TextsIn("English").Keys;
            Assert.That(models, Is.SubsetOf(known));
            foreach (var name in EditorBuildSettings.scenes.Select(scene => Path.GetFileNameWithoutExtension(scene.path)).Where(name => name != RaceSetup.Menu && name != RaceSetup.Title && !name.Contains("Test")))
                Assert.That(known.Contains($"track.{name}") != known.Contains($"arena.{name}"), $"{name} is either a Track or an Arena");
        }

        [Test]
        public void Every_kind_of_contest_has_a_name_and_can_be_started()
        {
            var kinds = System.Enum.GetNames(typeof(ContestKind));
            Assert.That(kinds.SelectMany(kind => new[] { $"contest.{kind}", $"contest.{kind}.about", $"contest.{kind}.start", $"{kind.ToLowerInvariant()}.starts-in", $"{kind.ToLowerInvariant()}.again", $"{kind.ToLowerInvariant()}.restart" }), Is.SubsetOf(TextsIn("English").Keys));
        }

        [Test]
        public void The_menu_can_say_why_a_contest_can_not_be_started() =>
            Assert.That(System.Enum.GetNames(typeof(StartProblem)).Select(problem => $"menu.problem.{problem}"), Is.SubsetOf(TextsIn("English").Keys));

        [Test]
        public void Every_Award_has_a_name_and_says_what_it_is_for()
        {
            var awards = System.Enum.GetValues(typeof(Award)).Cast<Award>().Where(award => award != Award.None).ToArray();
            Assert.That(awards.SelectMany(award => new[] { $"award.{award}", $"award.{award}.for" }), Is.SubsetOf(TextsIn("English").Keys));
            foreach (var language in Languages) Assert.That(awards.Select(award => TextsIn(language)[$"award.{award}.for"]), Has.All.Contain("{0}"));
        }

        [Test]
        public void The_help_explains_every_Power_Up()
        {
            var kinds = System.Enum.GetValues(typeof(PowerUp)).Cast<PowerUp>().Where(kind => kind != PowerUp.None);
            Assert.That(kinds.SelectMany(kind => new[] { $"power-up.{kind}", $"power-up.{kind}.about" }), Is.SubsetOf(TextsIn("English").Keys));
        }

        [Test]
        public void The_help_can_name_everything_that_a_Player_drives_with()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.That(DrivingButtons.Groups.Select(group => $"control.{DrivingButtons.ToPause(group)}").Distinct(), Is.SubsetOf(TextsIn("English").Keys));
            foreach (var group in DrivingButtons.Groups)
                foreach (DrivingAction action in System.Enum.GetValues(typeof(DrivingAction)))
                {
                    var buttons = DrivingButtons.For(actions, action, group);
                    Assert.That(buttons, Is.Not.Empty, $"{action} with {group}");
                    // Letters are their own names.
                    Assert.That(buttons.Where(button => button.Length > 1).Select(button => $"control.{button}").Append($"help.{group}").Append($"help.{action}"), Is.SubsetOf(TextsIn("English").Keys));
                }
        }

        static Dictionary<string, string> TextsIn(string language) => Texts.Read(Resources.Load<TextAsset>($"Texts/{language}").text);

        static IEnumerable<string> ValuesOf(string text) => Regex.Matches(text, @"\{\d\}").Select(match => match.Value);
    }
}
