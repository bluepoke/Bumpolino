using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the rear wheels raise dust on whatever is loose, in its colour and the more the faster they roll. Whoever lands
    /// after a flight raises a cloud of it all around, on every ground but water. In the rain it is spray instead, on hard
    /// ground too.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class WheelDust : MonoBehaviour
    {
        const int FirstRearWheel = 2;
        const int Wheels = 4;

        // m/s
        const float SlowestRaising = 4f;
        const float SpeedForMost = 20f;
        const float SlowestFall = 2.5f;
        const float FallForMost = 9f;

        const float PuffsPerMetre = 1.4f;
        const int MostPuffsPerWheel = 11;
        const float SecondsOfFlight = 0.3f;
        const float ShareOfSpeedKept = 0.15f;
        const float ShareAboveGround = 0.4f;

        const float ThickestDust = 0.62f;
        const float ThickestSpray = 0.45f;

        // So that a whole row of Vehicles can be seen through the dust of those in front. m between two of them.
        const float ShareInFrontOfOthers = 0.25f;
        const float CloseBehind = 7f;
        const float FarBehind = 22f;

        static readonly Color Snow = new Color(0.95f, 0.97f, 1f);
        static readonly Color OfHardGround = new Color(0.82f, 0.81f, 0.79f);
        static readonly Color Spray = new Color(0.86f, 0.93f, 1f);

        [SerializeField] Contest race;
        [SerializeField] WheelSounds grounds;
        [SerializeField, Tooltip("Only matters where the road has no asphalt")] Color colourOfRoad = new Color(0.82f, 0.68f, 0.5f);
        [SerializeField] Color colourOfLand = new Color(0.8f, 0.75f, 0.56f);

        readonly Dictionary<Vehicle, Flight> flights = new Dictionary<Vehicle, Flight>();
        ParticleSystem puffs;

        void Awake() => puffs = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            foreach (var vehicle in race.Standings)
                if (vehicle) Follow(vehicle);
        }

        void Follow(Vehicle vehicle)
        {
            if (!flights.TryGetValue(vehicle, out var flight)) flights[vehicle] = flight = new Flight();
            var velocity = vehicle.GetComponent<Rigidbody>().linearVelocity;
            if (!vehicle.IsGrounded)
            {
                flight.Seconds += Time.deltaTime;
                flight.Fall = -velocity.y;
                return;
            }
            if (flight.Seconds > SecondsOfFlight && flight.Fall > SlowestFall) TouchDown(vehicle, velocity, Mathf.InverseLerp(SlowestFall, FallForMost, flight.Fall));
            flight.Seconds = 0f;
            Roll(vehicle, velocity, flight);
        }

        void Roll(Vehicle vehicle, Vector3 velocity, Flight flight)
        {
            var speed = velocity.magnitude;
            if (speed < SlowestRaising) return;
            var force = Mathf.InverseLerp(SlowestRaising, SpeedForMost, speed);
            flight.PuffsDue += PuffsPerMetre * speed * Time.deltaTime;
            if (flight.PuffsDue < 1f) return;
            var thickness = Mathf.Lerp(0.6f, 1f, force) * Mathf.Lerp(ShareInFrontOfOthers, 1f, Mathf.InverseLerp(CloseBehind, FarBehind, MetresToNextBehind(vehicle, velocity)));
            for (; flight.PuffsDue >= 1f; flight.PuffsDue--)
                for (var wheel = FirstRearWheel; wheel < Wheels; wheel++)
                {
                    var place = PlaceOf(vehicle, wheel);
                    if (!IsRaisedFrom(grounds.GroundAt(place), out var colour)) continue;
                    Raise(place - velocity * (Random.value * Time.deltaTime), velocity * ShareOfSpeedKept + Vector3.up * Random.Range(0.4f, 1.2f), Mathf.Lerp(1.2f, 2.4f, force), colour, thickness);
                }
        }

        /// <summary>Infinite if nobody follows.</summary>
        float MetresToNextBehind(Vehicle vehicle, Vector3 velocity)
        {
            var least = float.PositiveInfinity;
            foreach (var other in race.Standings)
            {
                if (!other || other == vehicle || other.IsOut) continue;
                var way = other.transform.position - vehicle.transform.position;
                if (Vector3.Dot(way, velocity) < 0f) least = Mathf.Min(least, way.magnitude);
            }
            return least;
        }

        void TouchDown(Vehicle vehicle, Vector3 velocity, float force)
        {
            for (var wheel = 0; wheel < Wheels; wheel++)
            {
                var place = PlaceOf(vehicle, wheel);
                var ground = grounds.GroundAt(place);
                if (ground == WheelGround.Water) continue;
                if (!IsRaisedFrom(ground, out var colour)) colour = OfHardGround;
                var outwards = Vector3.ProjectOnPlane(place - vehicle.transform.position, Vector3.up).normalized;
                for (var i = Mathf.RoundToInt(Mathf.Lerp(3f, MostPuffsPerWheel, force)); i > 0; i--)
                    Raise(place, Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * outwards * Random.Range(1.5f, 4.5f) + velocity * ShareOfSpeedKept + Vector3.up * Random.Range(0.3f, 1.3f), Mathf.Lerp(1.8f, 2.8f, force), colour, 1f);
            }
        }

        bool IsRaining => race.Venue.Weather == Weather.Rain;

        /// <param name="colour">That of its dust or spray. Means nothing if there is none.</param>
        bool IsRaisedFrom(WheelGround ground, out Color colour)
        {
            if (IsRaining)
            {
                colour = Spray;
                // There the drops fly.
                return ground != WheelGround.Water;
            }
            colour = ground switch
            {
                WheelGround.Snow => Snow,
                WheelGround.Gravel when race is Race { Track: { IsUnpaved: true } } => colourOfRoad,
                _ => colourOfLand
            };
            return ground is WheelGround.Grass or WheelGround.Sand or WheelGround.Gravel or WheelGround.Snow;
        }

        static Vector3 PlaceOf(Vehicle vehicle, int wheel) => vehicle.transform.TransformPoint(vehicle.WheelContactPoint(wheel));

        /// <param name="thickness">A share of the thickest there is.</param>
        void Raise(Vector3 place, Vector3 velocity, float size, Color colour, float thickness)
        {
            size *= Random.Range(0.8f, 1.25f);
            colour *= Random.Range(0.92f, 1.08f);
            colour.a = (IsRaining ? ThickestSpray : ThickestDust) * thickness;
            puffs.LetOutOne(new ParticleSystem.EmitParams
            {
                // So that the ground doesn't cut off its lower half.
                position = place + Vector3.up * (size * ShareAboveGround),
                velocity = velocity + Random.insideUnitSphere * 0.5f,
                startLifetime = Random.Range(0.7f, 1.3f),
                startSize = size,
                startColor = WeatherLook.InThisLight(colour)
            });
        }

        sealed class Flight
        {
            /// <summary>Since the wheels have left the ground. 0 as long as they are on it.</summary>
            public float Seconds;

            /// <summary>m/s downwards when it was last in the air.</summary>
            public float Fall;

            public float PuffsDue;
        }
    }
}
