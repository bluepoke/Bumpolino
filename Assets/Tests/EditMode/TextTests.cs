using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Bumpolino.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), "\"((?:menu|race)\\.[a-z-]+|player|bot|language)\"").Select(match => match.Groups[1].Value)).Distinct().ToArray();
            Assert.That(asked, Is.Not.Empty);
            Assert.That(asked, Is.SubsetOf(TextsIn("English").Keys));
        }

        [Test]
        public void Every_Vehicle_and_every_Track_has_a_name()
        {
            var models = AssetDatabase.LoadAssetAtPath<Simulation.VehicleModels>("Assets/Vehicles/Vehicle Models.asset").All.Select(model => $"vehicle.{model.name}");
            var tracks = EditorBuildSettings.scenes.Select(scene => Path.GetFileNameWithoutExtension(scene.path)).Where(name => name != "Menu" && !name.Contains("Test")).Select(name => $"track.{name}");
            Assert.That(models.Concat(tracks), Is.SubsetOf(TextsIn("English").Keys));
        }

        static Dictionary<string, string> TextsIn(string language) => Texts.Read(Resources.Load<TextAsset>($"Texts/{language}").text);

        static IEnumerable<string> ValuesOf(string text) => Regex.Matches(text, @"\{\d\}").Select(match => match.Value);
    }
}
