using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>The recordings that each sound chooses from.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Sound Set")]
    public sealed class SoundSet : ScriptableObject
    {
        // That of Unity decides about the Race, which must not depend on what is heard.
        static readonly System.Random Random = new System.Random();

        [SerializeField] Entry[] entries;

        Dictionary<Sound, Entry> known;

        /// <summary>From 0 to just below 1, for everything about a sound that is left to chance.</summary>
        public static float Chance => Random.Next(1 << 20) / (float)(1 << 20);

        /// <summary>One by chance.</summary>
        /// <param name="volume">How loud it is compared to the others.</param>
        public AudioClip Choose(Sound sound, out float volume)
        {
            known ??= entries.ToDictionary(entry => entry.sound);
            var found = known[sound];
            volume = found.volume;
            return found.clips[(int)(Chance * found.clips.Length)];
        }

        [Serializable]
        struct Entry
        {
            public Sound sound;
            [Range(0f, 1f)] public float volume;
            public AudioClip[] clips;
        }
    }
}
