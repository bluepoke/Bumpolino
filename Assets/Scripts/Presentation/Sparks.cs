using System;
using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Bumpolino.Presentation
{
    /// <summary>Lets sparks fly where Vehicles Bump each other, and where one hits a wall or an Obstacle hard.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class Sparks : MonoBehaviour
    {
        // m/s
        const float WeakestHit = 6f;
        const float HardestHit = 16f;

        const int Fewest = 16;
        const int Most = 50;
        const float ShareOfSpeedKept = 0.4f;

        [SerializeField] Contest race;

        readonly Dictionary<BumpCounter, Action<BumpCounter.Hit>> known = new Dictionary<BumpCounter, Action<BumpCounter.Hit>>();
        ParticleSystem sparks;

        void Awake() => sparks = GetComponent<ParticleSystem>();

        void OnDestroy()
        {
            foreach (var (bumps, fly) in known)
                if (bumps) bumps.HitSomething -= fly;
        }

        void LateUpdate()
        {
            foreach (var vehicle in race.Standings)
            {
                if (!vehicle) continue;
                var bumps = vehicle.GetComponent<BumpCounter>();
                if (known.ContainsKey(bumps)) continue;
                var body = vehicle.GetComponent<Rigidbody>();
                known[bumps] = hit => Fly(hit, body);
                bumps.HitSomething += known[bumps];
            }
        }

        void Fly(BumpCounter.Hit hit, Rigidbody body)
        {
            if (hit.IsOnGround) return;
            var isVehicle = hit.Other && hit.Other.TryGetComponent<Vehicle>(out _);
            var weakest = isVehicle ? BumpRules.WeakestBump : WeakestHit;
            if (hit.Speed < weakest) return;
            var force = Mathf.InverseLerp(weakest, HardestHit, hit.Speed);
            // Both Vehicles notice the same collision, so each adds its half.
            var count = Mathf.RoundToInt(Mathf.Lerp(Fewest, Most, force) * (isVehicle ? 0.5f : 1f));
            var along = Vector3.ProjectOnPlane(body.linearVelocity, hit.Normal) * ShareOfSpeedKept;
            for (var i = 0; i < count; i++)
                sparks.LetOutOne(new ParticleSystem.EmitParams
                {
                    position = hit.Point,
                    velocity = along + hit.Normal * Random.Range(1f, 4f) + Vector3.up * Random.Range(2f, 8f) + Random.insideUnitSphere * Mathf.Lerp(6f, 11f, force),
                    startLifetime = Random.Range(0.3f, 0.7f),
                    startSize = Random.Range(0.14f, 0.28f),
                    startColor = Color.Lerp(new Color(1f, 0.5f, 0.1f), new Color(1f, 0.95f, 0.6f), Random.value)
                });
        }
    }
}
