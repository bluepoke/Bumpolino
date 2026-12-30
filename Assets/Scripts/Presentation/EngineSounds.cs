using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the engine of every Vehicle be heard, higher the faster it turns in the current gear. Together they are never
    /// much louder than a single one. An electric one hums without gears, and its lightning crackles.
    /// </summary>
    [RequireComponent(typeof(Loudspeaker))]
    public sealed class EngineSounds : MonoBehaviour
    {
        const int Gears = 4;
        // In gears.
        const float SlowerToShiftDown = 0.35f;
        const float RevsIdle = 0.15f;
        const float RevsAfterShifting = 0.4f;
        const float RevsBeforeStart = 0.55f;
        const float RevsPerSecond = 2.5f;
        const float LowestPitch = 0.6f;
        const float HighestPitch = 1.6f;
        const float DifferenceOfPitch = 0.015f;
        const float VolumeOfOne = 0.34f;
        const float VolumeOfAll = 0.42f;
        const float VolumeCoasting = 0.5f;
        const float EffortPerSecond = 5f;
        const float SputtersPerSecond = 9f;
        const float VolumeOfCrackling = 0.16f;

        [SerializeField] Contest race;
        [SerializeField] AudioClip engine;
        [SerializeField, Tooltip("Of the lightning of electric Vehicles")] AudioClip crackling;

        readonly Dictionary<Vehicle, Engine> engines = new Dictionary<Vehicle, Engine>();
        Loudspeaker loudspeaker;

        void Awake() => loudspeaker = GetComponent<Loudspeaker>();

        void LateUpdate()
        {
            var power = 0f;
            foreach (var vehicle in race.Standings)
            {
                if (!vehicle) continue;
                if (!engines.TryGetValue(vehicle, out var own)) engines[vehicle] = own = AddEngine(vehicle);
                Run(own, vehicle);
                power += own.Volume * own.Volume + own.VolumeOfCrackling * own.VolumeOfCrackling;
            }
            var share = Mathf.Min(1f, VolumeOfAll / Mathf.Max(Mathf.Sqrt(power), 0.001f));
            foreach (var (vehicle, own) in engines)
            {
                own.Source.volume = vehicle ? own.Volume * share : 0f;
                if (own.Crackling) own.Crackling.volume = vehicle ? own.VolumeOfCrackling * share : 0f;
            }
        }

        Engine AddEngine(Vehicle vehicle) => new Engine
        {
            Source = loudspeaker.AddLoop(vehicle.Model.EngineSound ? vehicle.Model.EngineSound : engine),
            Crackling = vehicle.Model.IsElectric ? loudspeaker.AddLoop(crackling) : null,
            Lightning = vehicle.GetComponent<PoleLightning>()
        };

        void Run(Engine own, Vehicle vehicle)
        {
            var accelerates = vehicle.WantsToAccelerate && !vehicle.IsDriverless;
            own.Revs = Mathf.MoveTowards(own.Revs, RevsOf(own, vehicle, accelerates), Time.deltaTime * RevsPerSecond);
            own.Effort = Mathf.MoveTowards(own.Effort, accelerates ? 1f : 0f, Time.deltaTime * EffortPerSecond);
            // Two of the same pitch would sound like one that swells and fades.
            var ofItsOwn = 1f + DifferenceOfPitch * race.MarkerOf(vehicle);
            own.Source.pitch = vehicle.Model.EnginePitch * ofItsOwn * Mathf.Lerp(LowestPitch, HighestPitch, own.Revs) / Mathf.Sqrt(vehicle.Size);
            var heard = loudspeaker.Hear(vehicle, out var pan);
            own.Volume = VolumeOfOne * heard * Mathf.Lerp(VolumeCoasting, 1f, own.Effort);
            if (vehicle.IsLimping) own.Volume *= Mathf.PerlinNoise(Time.time * SputtersPerSecond, race.MarkerOf(vehicle)) > 0.45f ? 1f : 0.25f;
            if (vehicle.IsOut) own.Volume = 0f;
            own.Source.panStereo = pan;
            if (!own.Crackling) return;
            own.VolumeOfCrackling = vehicle.IsOut ? 0f : VolumeOfCrackling * heard * own.Lightning.Liveliness;
            own.Crackling.panStereo = pan;
        }

        /// <returns>From 0 to 1.</returns>
        static float RevsOf(Engine own, Vehicle vehicle, bool accelerates)
        {
            if (vehicle.IsHeld) return accelerates ? RevsBeforeStart : RevsIdle;
            var speed = Mathf.Abs(vehicle.ForwardSpeed) / vehicle.Stats.topSpeed * Gears;
            if (vehicle.Model.IsElectric) return Mathf.Lerp(RevsIdle, 1f, speed / Gears);
            // Beyond the last gear a Turbo just lets it turn faster.
            var gear = Mathf.Min(Mathf.FloorToInt(speed), Gears - 1);
            // Doesn't shift to and fro at a speed between two gears.
            if (gear > own.Gear || speed < own.Gear - SlowerToShiftDown) own.Gear = gear;
            return Mathf.Lerp(own.Gear > 0 ? RevsAfterShifting : RevsIdle, 1f, speed - own.Gear);
        }

        sealed class Engine
        {
            public AudioSource Source;

            /// <summary>Null if it is not electric.</summary>
            public AudioSource Crackling;

            public PoleLightning Lightning;
            public float Revs;
            public int Gear;

            /// <summary>0 when it coasts, 1 when it accelerates.</summary>
            public float Effort;

            /// <summary>Before all of them together are limited.</summary>
            public float Volume;
            public float VolumeOfCrackling;
        }
    }
}
