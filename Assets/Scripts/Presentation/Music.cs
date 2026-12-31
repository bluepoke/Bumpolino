using Bumpolino.Controls;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Plays the tune of the Setting, or of the menu, over and over.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class Music : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("Makes tunes that were recorded at different volumes equally loud")] float volume = 1f;

        AudioSource source;

        /// <summary>Of its volume, for as long as something else matters more.</summary>
        internal float Share { get; set; } = 1f;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.ignoreListenerVolume = true;
            // It goes on while the Race is paused.
            source.ignoreListenerPause = true;
            Volumes.Set(GameOptions.Load());
            Update();
        }

        void Update() => source.volume = volume * Volumes.Music * Share;
    }
}
