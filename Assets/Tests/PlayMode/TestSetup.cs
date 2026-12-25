using Bumpolino.Controls;
using Bumpolino.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>Whatever is set on this PC neither changes the tests nor is changed by them.</summary>
    [SetUpFixture]
    public class TestSetup
    {
        const string Place = "Settings of Tests";

        [OneTimeSetUp]
        public void StartAfresh() => Reset();

        [OneTimeTearDown]
        public void CleanUp()
        {
            PlayerPrefs.DeleteKey(Place);
            GameSettings.Place = "Settings";
        }

        /// <summary>As if somebody had come from the menu to the Track, but without Players. Everything is in English.</summary>
        public static void Reset()
        {
            GameSettings.Place = Place;
            PlayerPrefs.DeleteKey(Place);
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameSettings());
            Texts.Language = "English";
        }
    }
}
