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

        // A light touch must not hide a hard one.
        const float ClearlyHarder = 1.5f;

        // The news about the tank come less often than frames.
        const float SecondsToStopRefuelling = 0.25f;
        const float VolumeOfRefuelling = 0.8f;
        const float VolumeOfBees = 0.8f;
        const float ShareOfVolumePerSecond = 6f;

        const float DeepestVoice = 0.85f;
        const float DifferenceOfVoices = 0.05f;

        [SerializeField] Contest race;
        [SerializeField] AudioClip refuelling;
        [SerializeField, Tooltip("As long as they are around a Driver")] AudioClip bees;

        readonly Dictionary<Vehicle, Ears> known = new Dictionary<Vehicle, Ears>();
        readonly Dictionary<(Object, Object), (float time, float speed)> hits = new Dictionary<(Object, Object), (float, float)>();
        readonly HashSet<Tomato> falling = new HashSet<Tomato>();
        readonly HashSet<Tomato> landed = new HashSet<Tomato>();
        Loudspeaker loudspeaker;
        AudioSource pump;
        AudioSource buzzing;
        TurboSounds turbos;

        void Awake()
        {
            loudspeaker = GetComponent<Loudspeaker>();
            pump = loudspeaker.AddLoop(refuelling);
            buzzing = loudspeaker.AddLoop(bees);
            turbos = new TurboSounds(loudspeaker);
        }

        void OnDestroy()
        {
            foreach (var ears in known.Values) ears.Close();
        }

        void LateUpdate()
        {
            var (volume, volumeOfBees) = (0f, 0f);
            foreach (var vehicle in race.Standings)
            {
                if (!vehicle) continue;
                // What has happened before is over.
                if (!known.TryGetValue(vehicle, out var ears)) known[vehicle] = ears = new Ears(this, vehicle);
                ears.Listen(race.ProgressOf(vehicle));
                turbos.Listen(vehicle, ears.HasTurbo);
                if (ears.HasBees && loudspeaker.Hear(vehicle, out var side) * VolumeOfBees is var buzz && buzz > volumeOfBees)
                    (volumeOfBees, buzzing.panStereo) = (buzz, side);
                if (!ears.IsRefuelling) continue;
                var heard = loudspeaker.Hear(vehicle, out var pan) * VolumeOfRefuelling;
                if (heard <= volume) continue;
                volume = heard;
                pump.panStereo = pan;
                // As in a bottle that fills up.
                pump.pitch = Mathf.Lerp(0.8f, 1.4f, race.ProgressOf(vehicle).Fuel);
            }
            ListenToTomatoes();
            pump.volume = Mathf.MoveTowards(pump.volume, volume, Time.deltaTime * ShareOfVolumePerSecond);
            buzzing.volume = Mathf.MoveTowards(buzzing.volume, volumeOfBees, Time.deltaTime * ShareOfVolumePerSecond);
            turbos.Play();
        }

        /// <summary>They are heard from whoever they are meant for, who is close to them.</summary>
        void ListenToTomatoes()
        {
            falling.RemoveWhere(tomato => !tomato);
            landed.RemoveWhere(tomato => !tomato);
            foreach (var tomato in Tomato.All)
            {
                if (!tomato.HasLanded)
                {
                    if (falling.Add(tomato)) loudspeaker.PlayAnyway(Sound.Tomato, NearestTo(tomato), 1f, Mathf.Lerp(0.92f, 1.08f, SoundSet.Chance));
                }
                // Not one that had landed before this PC knew it.
                else if (landed.Add(tomato) && falling.Contains(tomato)) loudspeaker.PlayAnyway(Sound.Splat, NearestTo(tomato), 1f, Mathf.Lerp(0.92f, 1.08f, SoundSet.Chance));
            }
        }

        Vehicle NearestTo(Tomato tomato)
        {
            Vehicle nearest = null;
            foreach (var vehicle in race.StillIn)
                if (!nearest || Vector3.Distance(vehicle.transform.position, tomato.transform.position) < Vector3.Distance(nearest.transform.position, tomato.transform.position)) nearest = vehicle;
            return nearest;
        }

        /// <summary>Both Vehicles of a collision notice it, but it is heard only once.</summary>
        void Hear(Vehicle vehicle, BumpCounter.Hit hit)
        {
            if (hit.Speed < SofterThanHeard || hit.IsOnGround) return;
            Object other = hit.Other;
            var (one, two) = (vehicle.gameObject, other ? hit.Other.gameObject : null);
            if (IsHeard((one, two), hit.Speed) || other && IsHeard((two, one), hit.Speed)) return;
            hits[(one, two)] = (Time.time, hit.Speed);
            Vehicle otherVehicle = null;
            var sound = !other ? Sound.HitWall
                : hit.Other.TryGetComponent(out otherVehicle) ? Sound.HitVehicle
                : hit.Other.TryGetComponent<LooseObstacle>(out _) || hit.Other.TryGetComponent<Ball>(out _) ? Sound.HitLooseObstacle : Sound.HitWall;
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
            PowerUp.Magnet => Sound.Magnet,
            PowerUp.BeeSwarm => Sound.BeeSwarm,
            PowerUp.ScareHorn => Sound.ScareHorn,
            PowerUp.Swap => Sound.Swap,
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
            readonly CarriedPowerUp carried;

            int bumpsSeen;
            EjectionPhase phase;
            bool hadLanded;
            bool wasShakingHead;
            PowerUpState powers;
            float timeOfRefuelling = float.NegativeInfinity;
            float fuel;
            bool wasBoosted;
            bool wasOut;
            bool hadBalloon;
            int tomatoes;

            public Ears(VehicleSounds sounds, Vehicle vehicle)
            {
                this.sounds = sounds;
                this.vehicle = vehicle;
                bumps = vehicle.GetComponent<BumpCounter>();
                ejection = vehicle.GetComponent<Ejection>();
                driver = vehicle.GetComponent<EjectedDriver>();
                powerUps = vehicle.GetComponent<PowerUps>();
                carried = new CarriedPowerUp(powerUps.State.Carried);
                bumps.HitSomething += Hear;
                Remember(sounds.race.ProgressOf(vehicle));
            }

            public bool IsRefuelling => Time.time - timeOfRefuelling < SecondsToStopRefuelling;

            public bool HasBees => powerUps.State.HasBees;

            public bool HasTurbo => powerUps.State.HasTurbo;

            public void Close()
            {
                if (bumps) bumps.HitSomething -= Hear;
            }

            public void Listen(RaceProgress progress)
            {
                if (vehicle.IsOut)
                {
                    ListenToEjectorSeat(progress);
                    return;
                }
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

            /// <summary>Whatever else has just ended with it is not to be heard.</summary>
            void ListenToEjectorSeat(RaceProgress progress)
            {
                if (!wasOut)
                {
                    Play(Sound.EjectorSeat);
                    Say(Sound.Scream);
                }
                var hasBalloon = vehicle.GetComponent<EjectorSeat>().Balloon;
                if (hasBalloon && !hadBalloon) Play(Sound.Balloon);
                hadBalloon = hasBalloon;
                carried.Follow(PowerUp.None);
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
                if (driver.HasLanded && !hadLanded) Play(Sound.Thud);
                if (driver.IsShakingHead && !wasShakingHead) Say(Sound.HeadShake);
                if ((bumps.BumpsSeenHere > bumpsSeen || vehicle.TomatoesTaken > tomatoes) && !ejection.State.IsDriverOut) Say(Sound.Swearing);
            }

            void ListenToPowerUps()
            {
                var now = powerUps.State;
                var (found, used) = carried.Follow(now.Carried);
                // Is heard from both.
                if (used != PowerUp.None && used != PowerUp.Swap) Play(SoundOf(used));
                if (now.Swaps != powers.Swaps) Play(Sound.Swap);
                if (found != PowerUp.None) Play(Sound.Collect);
                if (now.IsSlipping && !powers.IsSlipping) Play(Sound.Slip);
                if (now.HasBees && !powers.HasBees) Say(Sound.Swearing);
            }

            void Remember(RaceProgress progress)
            {
                bumpsSeen = bumps.BumpsSeenHere;
                phase = ejection.State.Phase;
                hadLanded = driver.HasLanded;
                wasShakingHead = driver.IsShakingHead;
                powers = powerUps.State;
                fuel = progress.Fuel;
                wasBoosted = progress.SecondsLeftOfStartBoost > 0f;
                wasOut = vehicle.IsOut;
                tomatoes = vehicle.TomatoesTaken;
            }

            void Hear(BumpCounter.Hit hit) => sounds.Hear(vehicle, hit);

            void Play(Sound sound) => sounds.loudspeaker.Play(sound, vehicle);

            /// <summary>Every Driver has a voice of their own.</summary>
            void Say(Sound sound) => sounds.loudspeaker.Play(sound, vehicle, pitch: DeepestVoice + DifferenceOfVoices * sounds.race.MarkerOf(vehicle));
        }
    }
}
