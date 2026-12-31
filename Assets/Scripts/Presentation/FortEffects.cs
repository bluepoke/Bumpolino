using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the cannons of the Fort roar and smoke when they fire, and the road burst where the balls land.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class FortEffects : MonoBehaviour
    {
        const int PuffsOfSmoke = 14;
        const int PuffsOfDust = 26;
        const float DifferenceInPitch = 0.12f;

        static readonly Color Smoke = new Color(0.9f, 0.88f, 0.85f, 0.75f);
        static readonly Color Dust = new Color(0.86f, 0.78f, 0.66f, 0.8f);

        [SerializeField] Contest race;
        [SerializeField] Fort fort;

        ParticleSystem puffs;
        Loudspeaker loudspeaker;
        double last;

        void Awake()
        {
            puffs = GetComponent<ParticleSystem>();
            loudspeaker = FindAnyObjectByType<Loudspeaker>();
        }

        void LateUpdate()
        {
            var now = race.SecondsSinceGreen;
            for (var shot = 0; shot < fort.ShotCount; shot++)
            {
                if (HasReached(shot, 0f, now)) Fire(shot);
                if (HasReached(shot, fort.SecondsOfFlight, now)) Land(shot);
            }
            last = now;
        }

        /// <summary>Whether so many seconds after a shot have passed since the last frame.</summary>
        bool HasReached(int shot, float seconds, double now)
        {
            var passed = fort.SecondsSinceShot(shot, now) - seconds;
            return passed >= 0f && passed < now - last;
        }

        void Fire(int shot)
        {
            var (from, to) = (fort.PlaceOfCannonball(shot, 0f), fort.PlaceOfCannonball(shot, 0.06f));
            var way = (to - from).normalized;
            for (var i = 0; i < PuffsOfSmoke; i++) Puff(to, way * Random.Range(1f, 9f) + Random.insideUnitSphere * 1.6f, Random.Range(1.8f, 3.4f), Smoke);
            if (loudspeaker) loudspeaker.PlayAt(Sound.FortCannon, from, Random.Range(1f - DifferenceInPitch, 1f + DifferenceInPitch));
        }

        void Land(int shot)
        {
            var place = fort.TargetOf(shot).position;
            for (var i = 0; i < PuffsOfDust; i++)
            {
                var outwards = Quaternion.Euler(0f, i * 360f / PuffsOfDust, 0f) * Vector3.forward;
                Puff(place + outwards + Vector3.up * 0.6f, outwards * Random.Range(2f, 6f) + Vector3.up * Random.Range(0.5f, 6f), Random.Range(1.6f, 3f), Dust);
            }
            if (loudspeaker) loudspeaker.PlayAt(Sound.CannonballImpact, place, Random.Range(1f - DifferenceInPitch, 1f + DifferenceInPitch));
        }

        void Puff(Vector3 place, Vector3 velocity, float size, Color colour)
        {
            var light = WeatherLook.InThisLight(colour);
            light.a = colour.a;
            puffs.LetOutOne(new ParticleSystem.EmitParams { position = place, velocity = velocity, startLifetime = Random.Range(0.8f, 1.6f), startSize = size, startColor = light });
        }
    }
}
