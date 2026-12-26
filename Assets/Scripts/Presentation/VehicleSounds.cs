using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets everything be heard that happens to the Vehicles and their Drivers. Compares their states from frame to frame,
    /// because a network game repeats steps to correct a prediction.
    /// </summary>
    // After everything that decides what is shown.
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(Loudspeaker))]
    public sealed class VehicleSounds : MonoBehaviour
    {
        // m/s
        const float SofterThanHeard = 2f;
        const float HardestHit = 13f;
        const float SoftestVolume = 0.2f;

        // Longer than it takes the Host to say that a Power-Up was not used after all.
        const float SecondsToTakeBack = 1f;

        // A light touch must not hide a hard one.
        const float ClearlyHarder = 1.5f;
        const float SteepestGround = 45f;

        // The news about the tank come less often than frames.
        const float SecondsToStopRefuelling = 0.25f;
        const float VolumeOfRefuelling = 0.8f;
        const float ShareOfVolumePerSecond = 6f;

        const float DeepestVoice = 0.85f;
        const float DifferenceOfVoices = 0.05f;

        [SerializeField] Race race;
        [SerializeField] AudioClip refuelling;

        readonly Dictionary<Vehicle, Ears> known = new Dictionary<Vehicle, Ears>();
        readonly Dictionary<(Object, Object), (float time, float speed)> hits = new Dictionary<(Object, Object), (float, float)>();
        Loudspeaker loudspeaker;
        AudioSource pump;

        void Awake()
        {
            loudspeaker = GetComponent<Loudspeaker>();
            pump = loudspeaker.AddLoop(refuelling);
        }

        void OnDestroy()
        {
            foreach (var ears in known.Values) ears.Close();
        }

        void LateUpdate()
        {
            var volume = 0f;
            foreach (var vehicle in race.Standings)
            {
                if (!vehicle) continue;
                // What has happened before is over.
                if (!known.TryGetValue(vehicle, out var ears)) known[vehicle] = ears = new Ears(this, vehicle);
                ears.Listen(race.ProgressOf(vehicle));
                if (!ears.IsRefuelling) continue;
                var heard = loudspeaker.Hear(vehicle, out var pan) * VolumeOfRefuelling;
                if (heard <= volume) continue;
                volume = heard;
                pump.panStereo = pan;
                // As in a bottle that fills up.
                pump.pitch = Mathf.Lerp(0.8f, 1.4f, race.ProgressOf(vehicle).Fuel);
            }
            pump.volume = Mathf.MoveTowards(pump.volume, volume, Time.deltaTime * ShareOfVolumePerSecond);
        }

        /// <summary>Both Vehicles of a collision notice it, but it is heard only once.</summary>
        void Hear(Vehicle vehicle, BumpCounter.Hit hit)
        {
            if (hit.Speed < SofterThanHeard || !hit.Other && Vector3.Angle(hit.Normal, Vector3.up) < SteepestGround) return;
            Object other = hit.Other;
            var (one, two) = (vehicle.gameObject, other ? hit.Other.gameObject : null);
            if (IsHeard((one, two), hit.Speed) || other && IsHeard((two, one), hit.Speed)) return;
            hits[(one, two)] = (Time.time, hit.Speed);
            Vehicle otherVehicle = null;
            var sound = !other ? Sound.HitWall
                : hit.Other.TryGetComponent(out otherVehicle) ? Sound.HitVehicle
                : hit.Other.TryGetComponent<LooseObstacle>(out _) ? Sound.HitLooseObstacle : Sound.HitWall;
            // The own Vehicle is heard best, whichever of the two has noticed it first.
            loudspeaker.PlayAnyway(sound, otherVehicle && loudspeaker.IsOwn(otherVehicle) ? otherVehicle : vehicle, Mathf.Lerp(SoftestVolume, 1f, Mathf.InverseLerp(SofterThanHeard, HardestHit, hit.Speed)), Mathf.Lerp(0.9f, 1.1f, SoundSet.Chance));
        }

        bool IsHeard((Object, Object) pair, float speed) =>
            hits.TryGetValue(pair, out var last) && Time.time - last.time < Loudspeaker.SecondsToRepeat && speed < last.speed * ClearlyHarder;

        static Sound SoundOf(PowerUp used) => used switch
        {
            PowerUp.Turbo => Sound.Turbo,
            PowerUp.OilSlick => Sound.OilSlick,
            PowerUp.Shield => Sound.Shield,
            PowerUp.GiantCar => Sound.GiantCar,
            PowerUp.JumpSpring => Sound.JumpSpring,
            _ => Sound.BoxingGlove
        };

        /// <summary>Knows how a Vehicle was in the last frame.</summary>
        sealed class Ears
        {
            readonly VehicleSounds sounds;
            readonly Vehicle vehicle;
            readonly BumpCounter bumps;
            readonly Ejection ejection;
            readonly EjectedDriver driver;
            readonly PowerUps powerUps;

            int bumpsSeen;
            EjectionPhase phase;
            bool wasShakingHead;
            PowerUpState powers;
            PowerUp lastUsed;
            float timeOfUse = float.NegativeInfinity;
            float timeOfRefuelling = float.NegativeInfinity;
            float fuel;
            bool wasBoosted;

            public Ears(VehicleSounds sounds, Vehicle vehicle)
            {
                this.sounds = sounds;
                this.vehicle = vehicle;
                bumps = vehicle.GetComponent<BumpCounter>();
                ejection = vehicle.GetComponent<Ejection>();
                driver = vehicle.GetComponent<EjectedDriver>();
                powerUps = vehicle.GetComponent<PowerUps>();
                bumps.HitSomething += Hear;
                Remember(sounds.race.ProgressOf(vehicle));
            }

            public bool IsRefuelling => Time.time - timeOfRefuelling < SecondsToStopRefuelling;

            public void Close()
            {
                if (bumps) bumps.HitSomething -= Hear;
            }

            public void Listen(RaceProgress progress)
            {
                if (progress.SecondsLeftOfStartBoost > 0f && !wasBoosted) Play(Sound.StartBoost);
                ListenToDriver();
                ListenToPowerUps();
                if (progress.Fuel > fuel)
                {
                    timeOfRefuelling = Time.time;
                    if (progress.Fuel >= 1f) Play(Sound.TankFull);
                }
                Remember(progress);
            }

            void ListenToDriver()
            {
                var now = ejection.State.Phase;
                if (now != phase && now == EjectionPhase.Flying)
                {
                    Play(Sound.Crash);
                    Say(Sound.Scream);
                }
                if (now != phase && now == EjectionPhase.GettingUp) Play(Sound.Thud);
                if (driver.IsShakingHead && !wasShakingHead) Say(Sound.HeadShake);
                if (bumps.BumpsSeenHere > bumpsSeen && !ejection.State.IsDriverOut) Say(Sound.Swearing);
            }

            void ListenToPowerUps()
            {
                var now = powerUps.State;
                if (powers.Carried != PowerUp.None && now.Carried == PowerUp.None)
                {
                    lastUsed = powers.Carried;
                    timeOfUse = Time.time;
                    Play(SoundOf(lastUsed));
                }
                // Otherwise it was not used after all, as this PC had predicted.
                var isNew = now.Carried != lastUsed || Time.time - timeOfUse > SecondsToTakeBack;
                if (powers.Carried == PowerUp.None && now.Carried != PowerUp.None && isNew) Play(Sound.Collect);
                if (now.IsSlipping && !powers.IsSlipping) Play(Sound.Slip);
            }

            void Remember(RaceProgress progress)
            {
                bumpsSeen = bumps.BumpsSeenHere;
                phase = ejection.State.Phase;
                wasShakingHead = driver.IsShakingHead;
                powers = powerUps.State;
                fuel = progress.Fuel;
                wasBoosted = progress.SecondsLeftOfStartBoost > 0f;
            }

            void Hear(BumpCounter.Hit hit) => sounds.Hear(vehicle, hit);

            void Play(Sound sound) => sounds.loudspeaker.Play(sound, vehicle);

            /// <summary>Every Driver has a voice of their own.</summary>
            void Say(Sound sound) => sounds.loudspeaker.Play(sound, vehicle, pitch: DeepestVoice + DifferenceOfVoices * sounds.race.MarkerOf(vehicle));
        }
    }
}
