using System.Collections.Generic;
using Bumpolino.Controls;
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

        readonly Dictionary<Vehicle, CrashWatch> watched = new Dictionary<Vehicle, CrashWatch>();
        SharedZoom zoom;
        bool isWanted;
        float secondsLeft;

        public bool IsShaking => secondsLeft > 0f;

        void Awake()
        {
            zoom = GetComponent<SharedZoom>();
            // Those of this PC, not those of the Leader in a network game.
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
                if (!watched.TryGetValue(vehicle, out var one)) watched[vehicle] = one = new CrashWatch(vehicle);
                if (one.HasCrashed(out _)) secondsLeft = Seconds;
            }
            if (!IsShaking) return;
            secondsLeft -= Time.deltaTime;
            var strength = MostDegrees * Mathf.Clamp01(secondsLeft / Seconds);
            transform.rotation *= Quaternion.Euler(strength * Swing(0f), strength * Swing(10f), strength * Swing(20f));
        }

        /// <returns>From -1 to 1.</returns>
        static float Swing(float row) => Mathf.Clamp(2f * Mathf.PerlinNoise(Time.time * ShakesPerSecond, row) - 1f, -1f, 1f);
    }
}
