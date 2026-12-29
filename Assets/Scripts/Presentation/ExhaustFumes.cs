using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets every Vehicle with an engine puff small clouds out of its exhausts, some while it stands and far more when it accelerates.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class ExhaustFumes : MonoBehaviour
    {
        const float PuffsPerSecondIdle = 9f;
        const float PuffsPerSecondAccelerating = 32f;
        const float ShareOfSpeedKept = 0.35f;
        const float SecondsBetweenSearches = 0.5f;

        // m from the middle of the Vehicle, close enough for every Vehicle Model.
        static readonly Vector3[] Exhausts = { new Vector3(-0.35f, -0.32f, -2f), new Vector3(0.35f, -0.32f, -2f) };

        readonly Dictionary<Vehicle, float> due = new Dictionary<Vehicle, float>();
        ParticleSystem puffs;
        Vehicle[] vehicles = new Vehicle[0];
        float secondsToSearch;

        void Awake() => puffs = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            // Vehicles join and leave at any time.
            secondsToSearch -= Time.deltaTime;
            if (secondsToSearch <= 0f)
            {
                secondsToSearch = SecondsBetweenSearches;
                vehicles = FindObjectsByType<Vehicle>();
            }
            foreach (var vehicle in vehicles)
                if (vehicle && HasRunningEngine(vehicle)) Puff(vehicle);
        }

        /// <summary>Not with an empty tank, and with a Turbo there are flames instead.</summary>
        static bool HasRunningEngine(Vehicle vehicle) => vehicle.isActiveAndEnabled && !vehicle.Model.IsElectric && !vehicle.IsLimping && !vehicle.IsBoosted;

        void Puff(Vehicle vehicle)
        {
            var isAccelerating = vehicle.WantsToAccelerate && !vehicle.IsDriverless;
            due.TryGetValue(vehicle, out var count);
            count += Time.deltaTime * (isAccelerating ? PuffsPerSecondAccelerating : PuffsPerSecondIdle);
            var velocity = vehicle.GetComponent<Rigidbody>().linearVelocity;
            for (; count >= 1f; count--)
                foreach (var exhaust in Exhausts) Emit(vehicle.transform, exhaust, velocity, isAccelerating);
            due[vehicle] = count;
        }

        void Emit(Transform vehicle, Vector3 exhaust, Vector3 velocity, bool isAccelerating)
        {
            var grey = Random.Range(0.55f, 0.8f);
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = vehicle.TransformPoint(exhaust) - velocity * (Random.value * Time.deltaTime),
                velocity = velocity * ShareOfSpeedKept - vehicle.forward * Random.Range(0.8f, 1.8f) + Vector3.up * Random.Range(0.3f, 0.9f),
                startLifetime = Random.Range(0.8f, 1.4f),
                startSize = Random.Range(0.9f, 1.4f) * (isAccelerating ? 1.5f : 1f),
                startColor = WeatherLook.InThisLight(new Color(grey, grey, grey, isAccelerating ? 0.6f : 0.45f))
            }, 1);
        }
    }
}
