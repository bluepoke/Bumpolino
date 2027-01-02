using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Notices every Crash in which a Vehicle is involved, whichever Driver is ejected. To be asked once in every frame.</summary>
    sealed class CrashWatch
    {
        // The Host may tell only a moment after the collision that it was a Crash.
        const float SecondsToTurnOut = 0.5f;

        // It is chance which of the two is told first about a collision.
        const float SecondsOfChance = 0.1f;

        readonly BumpCounter bumps;
        readonly Ejection own;

        // Everybody whom it has run into just now.
        readonly List<(Ejection ejection, float time)> met = new List<(Ejection, float)>();
        bool wasFlying;

        public CrashWatch(Vehicle vehicle)
        {
            bumps = vehicle.GetComponent<BumpCounter>();
            own = vehicle.GetComponent<Ejection>();
            wasFlying = IsFlying(own);
            bumps.HitSomething += Remember;
        }

        public void Close()
        {
            if (bumps) bumps.HitSomething -= Remember;
        }

        /// <summary>Whether its Driver, or that of somebody whom it has run into, has been ejected since the last frame.</summary>
        /// <param name="jolt">m/s by which that changed the speed of the Vehicle of whoever was ejected. The hardest if there were several.</param>
        public bool HasCrashed(out float jolt)
        {
            jolt = 0f;
            var hasCrashed = IsFlying(own) && !wasFlying;
            if (hasCrashed) jolt = own.State.Jolt;
            wasFlying = IsFlying(own);
            for (var i = met.Count - 1; i >= 0; i--)
            {
                var (ejection, time) = met[i];
                var isOver = !ejection || Time.time - time > SecondsToTurnOut;
                if (!isOver && !HasEjected(ejection, time)) continue;
                met.RemoveAt(i);
                if (isOver) continue;
                hasCrashed = true;
                jolt = Mathf.Max(jolt, ejection.State.Jolt);
            }
            return hasCrashed;
        }

        /// <summary>A mere touch is never a Crash, so whoever is ejected right after it has crashed into something else.</summary>
        void Remember(BumpCounter.Hit hit)
        {
            if (hit.Speed >= BumpRules.WeakestBump && hit.Other && hit.Other.TryGetComponent<Ejection>(out var other)) met.Add((other, Time.time));
        }

        /// <summary>Not if the Driver was in the air already.</summary>
        static bool HasEjected(Ejection ejection, float time) => IsFlying(ejection) && ejection.State.SecondsSinceCrash < Time.time - time + SecondsOfChance;

        static bool IsFlying(Ejection ejection) => ejection.State.Phase == EjectionPhase.Flying;
    }
}
