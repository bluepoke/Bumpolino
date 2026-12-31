using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets every Vehicle with an engine puff small clouds out of its exhausts, some while it stands and far more when it
    /// accelerates. Out of a chimney they come one by one and rise.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class ExhaustFumes : MonoBehaviour
    {
        const float PuffsPerSecondIdle = 9f;
        const float PuffsPerSecondAccelerating = 32f;
        const float ChimneyPuffsPerSecondIdle = 3f;
        const float ChimneyPuffsPerSecondAccelerating = 8f;
        const float ShareOfSpeedKept = 0.35f;
        const float SecondsBetweenSearches = 0.5f;

        // m from the middle of the Vehicle, close enough for every Vehicle Model without a chimney.
        static readonly Vector3[] Exhausts = { new Vector3(-0.35f, -0.32f, -2f), new Vector3(0.35f, -0.32f, -2f) };

        // Of a Vehicle that is thrown out of a Knockout, and of its ejector seat.
        const int PuffsToVanish = 45;
        const float SecondsToVanish = 0.5f;
        const float PuffsPerSecondOfSeat = 70f;

        readonly HashSet<Vehicle> vanished = new HashSet<Vehicle>();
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
            {
                if (!vehicle) continue;
                if (HasRunningEngine(vehicle)) Puff(vehicle);
                if (!vehicle.IsOut) vanished.Remove(vehicle);
                else if (vanished.Add(vehicle) && vehicle.SecondsOut < SecondsToVanish) Vanish(vehicle.transform.position);
                if (vehicle.TryGetComponent<EjectorSeat>(out var seat) && seat.IsFlying) FollowSeat(vehicle, seat.Rocket);
            }
        }

        /// <summary>Not with an empty tank, and with a Turbo there are flames instead.</summary>
        static bool HasRunningEngine(Vehicle vehicle) => vehicle.isActiveAndEnabled && !vehicle.IsOut && !vehicle.Model.IsElectric && !vehicle.IsLimping && !vehicle.IsBoosted;

        void Puff(Vehicle vehicle)
        {
            var isAccelerating = vehicle.WantsToAccelerate && !vehicle.IsDriverless;
            due.TryGetValue(vehicle, out var count);
            var hasChimney = vehicle.Model.HasChimney;
            var (idle, accelerating) = hasChimney ? (ChimneyPuffsPerSecondIdle, ChimneyPuffsPerSecondAccelerating) : (PuffsPerSecondIdle, PuffsPerSecondAccelerating);
            count += Time.deltaTime * (isAccelerating ? accelerating : idle);
            var velocity = vehicle.GetComponent<Rigidbody>().linearVelocity;
            for (; count >= 1f; count--)
                if (hasChimney) EmitFromChimney(vehicle, velocity, isAccelerating);
                else foreach (var exhaust in Exhausts) Emit(vehicle.transform, exhaust, velocity, isAccelerating);
            due[vehicle] = count;
        }

        /// <summary>Bright enough to be seen on a dark road from far above, and quickly on its way up, so that the Driver stays easy to see.</summary>
        void EmitFromChimney(Vehicle vehicle, Vector3 velocity, bool isAccelerating) =>
            EmitSmoke(vehicle.transform.TransformPoint(vehicle.Model.ChimneyTip), velocity * ShareOfSpeedKept + Vector3.up * Random.Range(2.2f, 3f),
                Random.Range(0.6f, 0.9f), Random.Range(1f, 1.2f) * (isAccelerating ? 1.4f : 1f) * vehicle.Size, Random.Range(0.75f, 0.95f));

        /// <summary>A cloud in the place of a Vehicle that is not there any more.</summary>
        void Vanish(Vector3 place)
        {
            for (var i = 0; i < PuffsToVanish; i++)
            {
                var way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y);
                EmitSmoke(place + way * 1.6f, way * Random.Range(1.5f, 5f), Random.Range(0.9f, 1.7f), Random.Range(2.2f, 4f), Random.Range(0.75f, 0.95f));
            }
        }

        void FollowSeat(Vehicle vehicle, Vector3 rocket)
        {
            due.TryGetValue(vehicle, out var count);
            for (count += Time.deltaTime * PuffsPerSecondOfSeat; count >= 1f; count--)
                EmitSmoke(rocket + Random.insideUnitSphere * 0.3f, Vector3.down * Random.Range(1f, 4f) + Random.insideUnitSphere, Random.Range(0.6f, 1.1f), Random.Range(1f, 1.7f), Random.Range(0.7f, 0.9f));
            due[vehicle] = count;
        }

        void EmitSmoke(Vector3 place, Vector3 velocity, float seconds, float size, float grey) => puffs.LetOutOne(new ParticleSystem.EmitParams
        {
            position = place,
            velocity = velocity,
            startLifetime = seconds,
            startSize = size,
            startColor = WeatherLook.InThisLight(new Color(grey, grey, grey, 0.85f))
        });

        void Emit(Transform vehicle, Vector3 exhaust, Vector3 velocity, bool isAccelerating)
        {
            var grey = Random.Range(0.55f, 0.8f);
            puffs.LetOutOne(new ParticleSystem.EmitParams
            {
                position = vehicle.TransformPoint(exhaust) - velocity * (Random.value * Time.deltaTime),
                velocity = velocity * ShareOfSpeedKept - vehicle.forward * Random.Range(0.8f, 1.8f) + Vector3.up * Random.Range(0.3f, 0.9f),
                startLifetime = Random.Range(0.8f, 1.4f),
                startSize = Random.Range(0.9f, 1.4f) * (isAccelerating ? 1.5f : 1f),
                startColor = WeatherLook.InThisLight(new Color(grey, grey, grey, isAccelerating ? 0.6f : 0.45f))
            });
        }
    }
}
