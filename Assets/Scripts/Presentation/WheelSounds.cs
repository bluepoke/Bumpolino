using System;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the wheels sound like the ground they roll on, and squeal where they drift on a hard one. There is one loop for
    /// each ground, as loud as all Vehicles on it together.
    /// </summary>
    [RequireComponent(typeof(Loudspeaker))]
    public sealed class WheelSounds : MonoBehaviour
    {
        // One on each side and each axle are enough.
        static readonly int[] Wheels = { 0, 3 };

        // m/s
        const float SlowestHeard = 1f;
        const float SpeedForLoudest = 22f;
        const float SlideToSqueal = 2.5f;
        const float SlideForLoudest = 8f;

        const float VolumeOfWheels = 0.32f;
        const float VolumeOfSqueal = 0.3f;
        const float LowestPitch = 0.75f;
        const float HighestPitch = 1.25f;
        const float ShareOfVolumePerSecond = 6f;

        static readonly int SnowFromId = Shader.PropertyToID("_SnowFrom");

        [SerializeField] Contest race;
        [SerializeField, Tooltip("In the order of the grounds")] AudioClip[] rolling;
        [SerializeField] AudioClip squeal;
        [SerializeField, Tooltip("What the land around the road is like, or the ground of an Arena")] WheelGround land;
        [SerializeField, Tooltip("Says from which height on there is snow. None if there is none")] Material landMaterial;

        Loudspeaker loudspeaker;
        Loop[] loops;
        Loop squealing;
        float snowFrom = float.PositiveInfinity;

        /// <summary>How loud the wheels are on a ground at the moment.</summary>
        public float VolumeOn(WheelGround ground) => loops[(int)ground].Source.volume;

        public float VolumeOfSquealing => squealing.Source.volume;

        void Awake()
        {
            loudspeaker = GetComponent<Loudspeaker>();
            loops = Array.ConvertAll(rolling, clip => new Loop(loudspeaker.AddLoop(clip)));
            squealing = new Loop(loudspeaker.AddLoop(squeal));
            if (landMaterial && landMaterial.HasFloat(SnowFromId)) snowFrom = landMaterial.GetFloat(SnowFromId);
        }

        void LateUpdate()
        {
            foreach (var vehicle in race.Standings)
                if (vehicle && vehicle.IsGrounded) Hear(vehicle);
            foreach (var loop in loops) loop.Show(VolumeOfWheels);
            squealing.Show(VolumeOfSqueal);
        }

        void Hear(Vehicle vehicle)
        {
            var body = vehicle.GetComponent<Rigidbody>();
            var heard = loudspeaker.Hear(vehicle, out var pan) / Wheels.Length;
            foreach (var wheel in Wheels)
            {
                var place = vehicle.transform.TransformPoint(vehicle.WheelContactPoint(wheel));
                var velocity = body.GetPointVelocity(place);
                var ground = GroundAt(place);
                var speed = Mathf.InverseLerp(SlowestHeard, SpeedForLoudest, velocity.magnitude);
                loops[(int)ground].Add(heard * Mathf.Sqrt(speed), pan, speed);
                if (!IsHard(ground)) continue;
                var slide = Mathf.InverseLerp(SlideToSqueal, SlideForLoudest, Mathf.Abs(Vector3.Dot(velocity, vehicle.transform.right)));
                squealing.Add(heard * slide, pan, slide);
            }
        }

        /// <summary>What a wheel at this place rolls on.</summary>
        public WheelGround GroundAt(Vector3 place)
        {
            if (race.Venue.IsWet(place)) return WheelGround.Water;
            // An Arena is all land.
            if (race is not Race { Track: var track }) return land;
            if (track.IsBesideRoad(place)) return place.y > snowFrom ? WheelGround.Snow : land;
            if (track.IsPlanked(track.NearestPoint(place))) return WheelGround.Wood;
            return track.IsUnpaved ? WheelGround.Gravel : WheelGround.Asphalt;
        }

        static bool IsHard(WheelGround ground) => ground is WheelGround.Asphalt or WheelGround.Paving;

        /// <summary>Collects in every frame what is heard on it.</summary>
        sealed class Loop
        {
            public readonly AudioSource Source;
            float power;
            float loudest;
            float pan;
            float share;

            public Loop(AudioSource source) => Source = source;

            /// <param name="speed">From 0 to 1.</param>
            public void Add(float volume, float side, float speed)
            {
                power += volume * volume;
                if (volume <= loudest) return;
                loudest = volume;
                pan = side;
                share = speed;
            }

            /// <param name="most">As loud as it gets.</param>
            public void Show(float most)
            {
                Source.volume = Mathf.MoveTowards(Source.volume, most * Mathf.Min(1f, Mathf.Sqrt(power)), Time.deltaTime * ShareOfVolumePerSecond);
                if (loudest > 0f)
                {
                    Source.panStereo = Mathf.MoveTowards(Source.panStereo, pan, Time.deltaTime * ShareOfVolumePerSecond);
                    Source.pitch = Mathf.Lerp(LowestPitch, HighestPitch, share);
                }
                power = loudest = 0f;
            }
        }
    }
}
