using Bumpolino.Controls;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>How loud the music and everything else is on this PC.</summary>
    public static class Volumes
    {
        /// <summary>From 0 to 1.</summary>
        public static float Music { get; private set; }

        /// <summary>From 0 to 1. The music does not depend on it.</summary>
        public static float Sounds { get; private set; }

        public static void Set(GameOptions options)
        {
            Music = ShareOf(options.MusicVolume);
            AudioListener.volume = Sounds = ShareOf(options.SoundVolume);
        }

        /// <summary>Each step sounds about as large as the others.</summary>
        static float ShareOf(int volume) => Mathf.Pow((float)volume / GameOptions.LoudestVolume, 2f);
    }
}
