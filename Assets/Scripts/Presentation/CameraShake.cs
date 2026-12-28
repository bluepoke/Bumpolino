using System.Collections.Generic;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shakes the camera slightly at a Crash in which one of the Vehicles that it follows is involved, whichever Driver is
    /// ejected. Not if that is switched off in the menu.
    /// </summary>
    // After everything else that moves the camera, which places it afresh in every frame, and before whatever is put on the
    // screen beside a Vehicle.
    [RequireComponent(typeof(SharedZoom)), DefaultExecutionOrder(70)]
    public sealed class CameraShake : MonoBehaviour
    {
        const float Seconds = 0.45f;
        const float MostDegrees = 0.55f;
        const float ShakesPerSecond = 13f;

        // The Host may tell only a moment after the collision that it was a Crash.
        const float SecondsToTurnOut = 0.5f;

        // It is chance which of the two is told first about a collision.
        const float SecondsOfChance = 0.1f;

        readonly Dictionary<Vehicle, Watched> watched = new Dictionary<Vehicle, Watched>();
        SharedZoom zoom;
        bool isWanted;
        float secondsLeft;

        public bool IsShaking => secondsLeft > 0f;

        void Awake()
        {
            zoom = GetComponent<SharedZoom>();
            // Those of this PC, not those of the Host in a network game.
            isWanted = GameOptions.Load().HasScreenShake;
        }

        void OnDestroy()
        {
            foreach (var one in watched.Values) one.Close();
        }

        void LateUpdate()
        {
            if (!isWanted) return;
            foreach (var vehicle in zoom.Followed)
            {
                if (!vehicle) continue;
                if (!watched.TryGetValue(vehicle, out var one)) watched[vehicle] = one = new Watched(vehicle);
                if (one.HasCrashed()) secondsLeft = Seconds;
            }
            if (!IsShaking) return;
            secondsLeft -= Time.deltaTime;
            var strength = MostDegrees * Mathf.Clamp01(secondsLeft / Seconds);
            transform.rotation *= Quaternion.Euler(strength * Swing(0f), strength * Swing(10f), strength * Swing(20f));
        }

        /// <returns>From -1 to 1.</returns>
        static float Swing(float row) => Mathf.Clamp(2f * Mathf.PerlinNoise(Time.time * ShakesPerSecond, row) - 1f, -1f, 1f);

        /// <summary>A Vehicle that is followed, and whomever it has run into just now.</summary>
        sealed class Watched
        {
            readonly BumpCounter bumps;
            readonly Ejection own;
            Ejection other;
            float timeOfHit;
            bool wasFlying;

            public Watched(Vehicle vehicle)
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

            /// <summary>Whether a Driver of the two has been ejected since the last frame.</summary>
            public bool HasCrashed()
            {
                var secondsSinceHit = Time.time - timeOfHit;
                // Not if the other Driver was in the air already.
                var hasOtherCrashed = other && IsFlying(other) && other.State.SecondsSinceCrash < secondsSinceHit + SecondsOfChance;
                if (hasOtherCrashed || secondsSinceHit > SecondsToTurnOut) other = null;
                var hasCrashed = hasOtherCrashed || IsFlying(own) && !wasFlying;
                wasFlying = IsFlying(own);
                return hasCrashed;
            }

            void Remember(BumpCounter.Hit hit)
            {
                if (!hit.Other || !hit.Other.TryGetComponent<Ejection>(out var met)) return;
                other = met;
                timeOfHit = Time.time;
            }

            static bool IsFlying(Ejection ejection) => ejection.State.Phase == EjectionPhase.Flying;
        }
    }
}
