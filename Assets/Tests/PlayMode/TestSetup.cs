using Bumpolino.Controls;
using Bumpolino.Networking;
using Bumpolino.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>Whatever is set on this PC neither changes the tests nor is changed by them.</summary>
    [SetUpFixture]
    public class TestSetup
    {
        // Two runs at the same time must not share them.
        static readonly string Key = $"Options of Tests {System.Diagnostics.Process.GetCurrentProcess().Id}";

        string usual;

        [OneTimeSetUp]
        public void StartAfresh()
        {
            usual = GameOptions.Key;
            LanBeacon.Port = 20000 + System.Diagnostics.Process.GetCurrentProcess().Id % 20000;
            Reset();
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            GameOptions.Key = Key;
            GameOptions.Forget();
            GameOptions.Key = usual;
        }

        /// <summary>As if somebody had come from the menu to the Track, but without Players. Everything is in English.</summary>
        public static void Reset()
        {
            GameOptions.Key = Key;
            PlayerPrefs.DeleteKey(Key);
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions());
            Texts.Language = "English";
            GameResolution.Monitor = new PretendedMonitor();
            GraphicsLevels.Set(new GameOptions());
        }
    }
}
