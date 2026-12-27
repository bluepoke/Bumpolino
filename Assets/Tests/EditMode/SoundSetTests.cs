using System.IO;
using System.Linq;
using Bumpolino.Presentation;
using NUnit.Framework;
using UnityEditor;

namespace Bumpolino.Tests
{
    /// <summary>The recordings that the game plays.</summary>
    public class SoundSetTests
    {
        [Test]
        public void Every_sound_has_a_recording([Values] Sound sound)
        {
            var sounds = AssetDatabase.LoadAssetAtPath<SoundSet>("Assets/Sounds/Sound Set.asset");
            for (var i = 0; i < 10; i++) Assert.That(sounds.Choose(sound, out var volume) && volume > 0f, Is.True);
        }

        [Test]
        public void Every_sound_and_every_tune_is_in_the_licence_list()
        {
            var recordings = new[] { "Assets/Sounds", "Assets/Music" }.SelectMany(Directory.GetFiles).Where(file => file.EndsWith(".wav") || file.EndsWith(".ogg") || file.EndsWith(".mp3"))
                .Select(Path.GetFileNameWithoutExtension).ToArray();
            Assert.That(recordings, Is.Not.Empty);
            var list = File.ReadAllText("LICENSES.md");
            foreach (var recording in recordings) Assert.That(list, Does.Contain($"`{recording}`"));
        }
    }
}
