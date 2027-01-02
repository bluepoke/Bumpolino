using System;
using System.Collections.Generic;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Plays sounds as the Players on this PC hear them: from the side of the screen where they happen, those of their own
    /// Vehicles louder than the others, and quieter the farther away from the screen.
    /// </summary>
    public sealed class Loudspeaker : MonoBehaviour
    {
        const int MostAtOnce = 20;

        // The same one of the same Vehicle can't really happen again so soon. In a network game a wrong prediction takes it
        // back and repeats it.
        internal const float SecondsToRepeat = 0.3f;

        const float VolumeOfOthers = 0.45f;
        const float WidthOfStage = 0.7f;

        // Shares of the screen beyond its edge.
        const float HalfAsLoud = 0.35f;

        // m from the Vehicle that the Chase View follows, wherever that is.
        const float LoudestUntil = 12f;
        const float HalfAsLoudAfter = 22f;

        [SerializeField] SoundSet sounds;
        [SerializeField] LocalPlayers players;

        readonly AudioSource[] sources = new AudioSource[MostAtOnce];
        readonly List<AudioSource> loops = new List<AudioSource>();
        readonly float[] startedAt = new float[MostAtOnce];
        readonly Dictionary<(Sound, Vehicle), float> lastTimes = new Dictionary<(Sound, Vehicle), float>();
        bool isMuted;

        /// <summary>Raised for each sound that is heard once. Without a Vehicle if it is for everybody.</summary>
        public event Action<Sound, Vehicle> Played;

        /// <summary>Raised for each sound that is played once, with all that it takes to play it again.</summary>
        internal event Action<HeardSound> Heard;

        /// <summary>Whether it goes on without being heard.</summary>
        internal bool IsMuted
        {
            get => isMuted;
            set
            {
                isMuted = value;
                foreach (var source in GetComponents<AudioSource>()) source.mute = value;
            }
        }

        /// <summary>Those that go on.</summary>
        internal IReadOnlyList<AudioSource> Loops => loops;

        /// <summary>Unless it was only just heard.</summary>
        /// <param name="vehicle">Where it comes from. None if it is for everybody.</param>
        public void Play(Sound sound, Vehicle vehicle = null, float pitch = 1f)
        {
            if (lastTimes.TryGetValue((sound, vehicle), out var last) && Time.time - last < SecondsToRepeat) return;
            lastTimes[(sound, vehicle)] = Time.time;
            PlayAnyway(sound, vehicle, 1f, pitch);
        }

        /// <summary>Even if it was only just heard.</summary>
        public void PlayAnyway(Sound sound, Vehicle vehicle, float volume, float pitch)
        {
            var pan = 0f;
            var heard = vehicle ? Hear(vehicle, out pan) : 1f;
            Play(sound, volume, heard, pan, pitch, vehicle ? vehicle.transform.position : (Vector3?)null);
            Played?.Invoke(sound, vehicle);
        }

        /// <summary>From a place where no Vehicle is.</summary>
        public void PlayAt(Sound sound, Vector3 place, float pitch = 1f)
        {
            var heard = Hear(place, out var pan);
            Play(sound, 1f, heard, pan, pitch, place);
            Played?.Invoke(sound, null);
        }

        /// <param name="heard">Share of the volume that is left at the screen.</param>
        void Play(Sound sound, float volume, float heard, float pan, float pitch, Vector3? place)
        {
            var source = NextSource();
            source.clip = sounds.Choose(sound, out var usual);
            source.volume = volume * heard * usual;
            source.panStereo = pan;
            source.pitch = pitch;
            source.Play();
            Heard?.Invoke(new HeardSound { Clip = source.clip, Volume = volume * usual, Pitch = pitch, Place = place });
        }

        /// <param name="pan">From -1 on the left to 1 on the right.</param>
        /// <returns>How loud, from 0 to 1.</returns>
        public float Hear(Vehicle vehicle, out float pan)
        {
            var isOwn = IsOwn(vehicle);
            // Those who sit in front of the other Half must not hear it from there.
            return (isOwn ? 1f : VolumeOfOthers) * Hear(vehicle.transform.position, owner => owner == vehicle || !isOwn || !owner, out pan);
        }

        /// <summary>From a place where no Vehicle is.</summary>
        internal static float Hear(Vector3 place, out float pan) => Hear(place, _ => true, out pan);

        /// <param name="isHeardBy">Says for the owner of a view whether it is heard from there.</param>
        static float Hear(Vector3 place, Func<Vehicle, bool> isHeardBy, out float pan)
        {
            pan = 0f;
            if (!Camera.main) return 1f;
            var (loudest, sum) = (0f, 0f);
            foreach (var view in SplitScreen.Views)
            {
                if (!isHeardBy(view.Owner)) continue;
                var (heard, side) = HearIn(view.Camera, place);
                loudest = Mathf.Max(loudest, heard);
                sum += heard;
                pan += heard * side;
            }
            // Between the two Halves if it is in both, so that it never jumps from one to the other.
            if (sum > 0f) pan *= WidthOfStage / sum;
            return loudest;
        }

        /// <returns>How loud, from 0 to 1, and from where on the whole screen, from -1 on the left to 1 on the right.</returns>
        static (float heard, float side) HearIn(Camera view, Vector3 source)
        {
            if (ChaseView.Followed is { } followed) return HearAround(view, followed.transform.position, source);
            var place = view.WorldToViewportPoint(source);
            // Behind the camera it would be mirrored.
            if (place.z <= 0f) return (0f, 0f);
            var beyond = Mathf.Max(Mathf.Abs(place.x - 0.5f), Mathf.Abs(place.y - 0.5f)) - 0.5f;
            var across = Mathf.Lerp(view.rect.xMin, view.rect.xMax, place.x);
            return (1f / (1f + Mathf.Pow(Mathf.Max(0f, beyond) / HalfAsLoud, 2f)), 2f * across - 1f);
        }

        /// <summary>The same in the Chase View, where whoever is close behind is heard too, and whoever is at the horizon hardly is.</summary>
        static (float heard, float side) HearAround(Camera view, Vector3 middle, Vector3 source)
        {
            var beyond = Mathf.Max(0f, Vector3.Distance(middle, source) - LoudestUntil);
            return (1f / (1f + Mathf.Pow(beyond / HalfAsLoudAfter, 2f)), Mathf.Clamp(view.transform.InverseTransformPoint(source).x / LoudestUntil, -1f, 1f));
        }

        /// <summary>One for a sound that goes on.</summary>
        public AudioSource AddLoop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.mute = isMuted;
            loops.Add(source);
            // Several of the same must not start together, which would sound like a single louder one.
            source.time = SoundSet.Chance * clip.length * 0.99f;
            source.Play();
            return source;
        }

        /// <summary>Whether a Player on this PC drives it.</summary>
        public bool IsOwn(Vehicle vehicle)
        {
            foreach (var own in players.Vehicles)
                if (own == vehicle) return true;
            return false;
        }

        /// <summary>One that is silent, or else the one that has played the longest.</summary>
        AudioSource NextSource()
        {
            var next = 0;
            for (var i = 0; i < MostAtOnce; i++)
            {
                if (!sources[i])
                {
                    sources[i] = gameObject.AddComponent<AudioSource>();
                    sources[i].mute = isMuted;
                }
                if (!sources[i].isPlaying)
                {
                    next = i;
                    break;
                }
                if (startedAt[i] < startedAt[next]) next = i;
            }
            startedAt[next] = Time.time;
            return sources[next];
        }
    }
}
