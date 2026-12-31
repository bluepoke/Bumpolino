using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets a Highlight be heard as slowly as it is seen, and therefore deeper. The contest that goes on beneath is silent for
    /// so long, and the Music plays behind a wall.
    /// </summary>
    sealed class HighlightSounds
    {
        const float ShareOfMusic = 0.4f;

        // Hz
        const float HighestOfMusic = 700f;

        const int MostAtOnce = 16;

        readonly Loudspeaker loudspeaker;
        readonly Music music;
        readonly AudioLowPassFilter wall;
        readonly GameObject root = new GameObject("Sounds of Highlights");
        readonly AudioSource[] once = new AudioSource[MostAtOnce];
        readonly Dictionary<AudioSource, AudioSource> loops = new Dictionary<AudioSource, AudioSource>();
        int next;
        float now;

        public HighlightSounds(Loudspeaker loudspeaker)
        {
            this.loudspeaker = loudspeaker;
            loudspeaker.IsMuted = true;
            for (var i = 0; i < MostAtOnce; i++) once[i] = root.AddComponent<AudioSource>();
            music = Object.FindAnyObjectByType<Music>();
            if (!music) return;
            music.Share = ShareOfMusic;
            wall = music.gameObject.AddComponent<AudioLowPassFilter>();
            wall.cutoffFrequency = HighestOfMusic;
        }

        public void Leave()
        {
            if (loudspeaker) loudspeaker.IsMuted = false;
            if (music) music.Share = 1f;
            if (wall) Object.Destroy(wall);
            if (root) Object.Destroy(root);
        }

        /// <summary>Whatever was heard before is cut off.</summary>
        public void Begin(float seconds)
        {
            now = seconds;
            foreach (var source in once) source.Stop();
        }

        public void MoveOn(HighlightFrame[] moment, float seconds)
        {
            foreach (var frame in moment)
            {
                if (frame.Seconds <= now) continue;
                if (frame.Seconds > seconds) break;
                foreach (var sound in frame.Sounds) Play(sound);
                foreach (var (what, volume, pitch) in frame.Loops) Play(what, volume, pitch);
            }
            now = seconds;
        }

        void Play(HeardSound sound)
        {
            var source = once[next];
            next = (next + 1) % MostAtOnce;
            // From where it is to be seen now, and not from where the Player was looking.
            var pan = 0f;
            var heard = sound.Place is { } place ? Loudspeaker.Hear(place, out pan) : 1f;
            (source.clip, source.volume, source.panStereo, source.pitch) = (sound.Clip, sound.Volume * heard, pan, sound.Pitch * HighlightRules.Speed);
            source.Play();
        }

        void Play(AudioSource original, float volume, float pitch)
        {
            if (!original) return;
            if (!loops.TryGetValue(original, out var loop))
            {
                loops[original] = loop = root.AddComponent<AudioSource>();
                (loop.clip, loop.loop, loop.time) = (original.clip, true, original.time);
                loop.Play();
            }
            (loop.volume, loop.pitch) = (volume, pitch * HighlightRules.Speed);
        }
    }

    /// <summary>A sound that was heard once.</summary>
    struct HeardSound
    {
        public AudioClip Clip;

        /// <summary>From nearby, from 0 to 1.</summary>
        public float Volume;

        public float Pitch;

        /// <summary>None if it was for everybody.</summary>
        public Vector3? Place;
    }
}
