using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets Vehicles be heard that have a sound of their own as long as they have a Turbo, such as the jingle of the ice cream
    /// van. Several with the same one share it: whoever joins in does so in the middle of the tune, and it gets no louder than
    /// the one that is heard best.
    /// </summary>
    sealed class TurboSounds
    {
        const float Volume = 0.5f;
        const float ShareOfVolumePerSecond = 6f;

        readonly Loudspeaker loudspeaker;
        readonly Dictionary<AudioClip, Loop> loops = new Dictionary<AudioClip, Loop>();

        public TurboSounds(Loudspeaker loudspeaker) => this.loudspeaker = loudspeaker;

        public void Listen(Vehicle vehicle, bool hasTurbo)
        {
            var clip = vehicle.Model.TurboSound;
            if (!clip) return;
            // Before the first Turbo, so that it is ready then.
            if (!loops.TryGetValue(clip, out var loop)) loops[clip] = loop = new Loop { Source = loudspeaker.AddLoop(clip) };
            if (!hasTurbo || vehicle.IsOut) return;
            loop.HasTurbo = true;
            var heard = loudspeaker.Hear(vehicle, out var pan) * Volume;
            if (heard <= loop.Volume) return;
            loop.Volume = heard;
            loop.Source.panStereo = pan;
        }

        /// <summary>After it has listened to all of them.</summary>
        public void Play()
        {
            foreach (var loop in loops.Values)
            {
                if (loop.HasTurbo && !loop.HadTurbo) loop.Source.time = 0f;
                loop.Source.volume = Mathf.MoveTowards(loop.Source.volume, loop.Volume, Time.deltaTime * ShareOfVolumePerSecond);
                (loop.HadTurbo, loop.HasTurbo, loop.Volume) = (loop.HasTurbo, false, 0f);
            }
        }

        sealed class Loop
        {
            public AudioSource Source;

            /// <summary>Whether any of its Vehicles has one in this frame.</summary>
            public bool HasTurbo;

            public bool HadTurbo;

            /// <summary>Of the one that is heard best.</summary>
            public float Volume;
        }
    }
}
