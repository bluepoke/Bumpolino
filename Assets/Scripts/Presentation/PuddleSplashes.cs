using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the wheels of whoever drives through a Puddle make waves, and there or in the Sea at a higher speed throw up drops. The
    /// faster, the more of them and the farther they fly.
    /// </summary>
    [RequireComponent(typeof(Venue), typeof(PuddleSurfaces))]
    public sealed class PuddleSplashes : MonoBehaviour
    {
        const float SpeedForWaves = 0.5f;
        const float SpeedForDrops = 6f;
        const float SpeedForMostDrops = 17f;
        const float MetresBetweenWaves = 1.1f;
        const float DropsPerMetre = 70f;
        const float ShareOfMist = 0.12f;
        const float SecondsBetweenSearches = 0.5f;

        // Of the moving Obstacle, m from its middle.
        static readonly Vector3[] ObstacleWheels =
        {
            new Vector3(-0.85f, 0f, 1f), new Vector3(0.85f, 0f, 1f), new Vector3(-0.85f, 0f, -1.1f), new Vector3(0.85f, 0f, -1.1f)
        };

        [SerializeField] ParticleSystem drops;

        readonly List<Wheel> wheels = new List<Wheel>();
        Venue venue;
        PuddleSurfaces surfaces;
        float secondsToSearch;

        void Awake()
        {
            venue = GetComponent<Venue>();
            surfaces = GetComponent<PuddleSurfaces>();
        }

        void LateUpdate()
        {
            secondsToSearch -= Time.deltaTime;
            if (secondsToSearch <= 0f) FindWheels();
            foreach (var wheel in wheels)
                if (wheel.Body && wheel.Body.gameObject.activeInHierarchy) Splash(wheel);
        }

        /// <summary>Vehicles join and leave at any time.</summary>
        void FindWheels()
        {
            secondsToSearch = SecondsBetweenSearches;
            wheels.RemoveAll(wheel => !wheel.Body);
            foreach (var vehicle in FindObjectsByType<Vehicle>()) AddWheels(vehicle, vehicle);
            foreach (var obstacle in FindObjectsByType<MovingObstacle>()) AddWheels(obstacle, null);
        }

        void AddWheels(Component owner, Vehicle vehicle)
        {
            var body = owner.GetComponent<Rigidbody>();
            if (wheels.Exists(wheel => wheel.Body == body)) return;
            for (var i = 0; i < ObstacleWheels.Length; i++) wheels.Add(new Wheel { Body = body, Vehicle = vehicle, Index = i });
        }

        void Splash(Wheel wheel)
        {
            if (wheel.Vehicle && !wheel.Vehicle.IsGrounded) return;
            var local = wheel.Vehicle ? wheel.Vehicle.WheelContactPoint(wheel.Index) : ObstacleWheels[wheel.Index];
            var place = wheel.Body.transform.TransformPoint(local);
            if (!venue.IsWet(place)) return;

            var surface = new Vector3(place.x, Mathf.Max(place.y, venue.WaterLevelAt(place)), place.z);
            var velocity = wheel.Body.GetPointVelocity(place);
            var speed = velocity.magnitude;
            if (speed < SpeedForWaves) return;
            var metres = speed * Time.deltaTime;

            wheel.MetresToWave -= metres;
            if (wheel.MetresToWave <= 0f && venue.IsInPuddle(place))
            {
                wheel.MetresToWave = MetresBetweenWaves;
                surfaces.AddWave(place, Mathf.Lerp(0.35f, 1f, speed / SpeedForMostDrops));
            }

            var force = Mathf.InverseLerp(SpeedForDrops, SpeedForMostDrops, speed);
            wheel.DropsDue += DropsPerMetre * force * metres;
            var outwards = wheel.Body.rotation * (local.x < 0f ? Vector3.left : Vector3.right);
            for (; wheel.DropsDue >= 1f; wheel.DropsDue--) Throw(surface - velocity * (Random.value * Time.deltaTime), outwards, velocity, force);
        }

        void Throw(Vector3 place, Vector3 outwards, Vector3 velocity, float force)
        {
            var isMist = Random.value < ShareOfMist;
            var upwards = Random.Range(1.5f, 3f + 5.5f * force) * (isMist ? 0.7f : 1f);
            var flight = outwards * Random.Range(0.5f, 2f + 7f * force) + velocity * Random.Range(0.05f, 0.4f) + Vector3.up * upwards;
            var gravity = -Physics.gravity.y * drops.main.gravityModifierMultiplier;
            drops.LetOutOne(new ParticleSystem.EmitParams
            {
                position = place + Vector3.up * 0.1f,
                velocity = flight,
                // Gone when they are back on the ground.
                startLifetime = 2f * upwards / gravity,
                startSize = isMist ? Random.Range(0.7f, 1.3f) : Random.Range(0.12f, 0.34f),
                startColor = WeatherLook.InThisLight(isMist ? new Color(1f, 1f, 1f, 0.22f) : Color.Lerp(new Color(0.62f, 0.86f, 1f, 0.9f), Color.white, Random.value))
            });
        }

        sealed class Wheel
        {
            public Rigidbody Body;
            /// <summary>None for the moving Obstacle.</summary>
            public Vehicle Vehicle;
            public int Index;
            public float MetresToWave;
            public float DropsDue;
        }
    }
}
