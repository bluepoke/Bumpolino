using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Dust, sparks, confetti and the like. They are not recorded, only that they were let out, and fly once more by themselves in the time
    /// of a Highlight.
    /// </summary>
    sealed class HighlightParticles
    {
        // Those that were let out earlier than the first picture are carried on to there in steps of so many seconds.
        const float SecondsPerStep = 0.05f;

        readonly Transform root;
        readonly Dictionary<(string, Material), ParticleSystem> copies = new Dictionary<(string, Material), ParticleSystem>();
        readonly Dictionary<ParticleSystem, ParticleSystem> copyOf = new Dictionary<ParticleSystem, ParticleSystem>();
        float now;

        public HighlightParticles()
        {
            root = new GameObject("Particles of Highlights").transform;
            root.gameObject.SetActive(false);
        }

        /// <summary>One that looks the same, and is still there when the original has gone. The same one for all that are alike.</summary>
        public ParticleSystem CopyOf(ParticleSystem original)
        {
            if (copyOf.TryGetValue(original, out var copy)) return copy;
            var kind = (original.name, original.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if (!copies.TryGetValue(kind, out copy)) copies[kind] = copy = Copy(original);
            return copyOf[original] = copy;
        }

        /// <summary>Nothing in it wakes up, because what is above is not active.</summary>
        ParticleSystem Copy(ParticleSystem original)
        {
            var copy = Object.Instantiate(original, root);
            foreach (var part in copy.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(part.gameObject);
            foreach (var other in copy.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(other);
            copy.gameObject.SetActive(true);
            copy.GetComponent<ParticleSystemRenderer>().forceRenderingOff = false;
            return copy;
        }

        /// <summary>Begins with a moment, and with whatever was in the air by then.</summary>
        public void Begin(HighlightFrame[] moment, float seconds)
        {
            root.gameObject.SetActive(true);
            foreach (var copy in copies.Values) copy.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            now = moment[0].Seconds;
            while (now < seconds) MoveOn(moment, Mathf.Min(seconds, now + SecondsPerStep));
        }

        public void MoveOn(HighlightFrame[] moment, float seconds)
        {
            foreach (var frame in moment)
            {
                if (frame.Seconds <= now) continue;
                if (frame.Seconds > seconds) break;
                foreach (var (what, how) in frame.Particles) what.Emit(how, 1);
            }
            foreach (var copy in copies.Values) copy.Simulate(seconds - now, false, false, false);
            now = seconds;
        }

        public void Close()
        {
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
