using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>What is heard in a Race, faster than real time.</summary>
    public class SoundTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };
        static readonly VehicleInput UsesPowerUp = new VehicleInput { UsePowerUp = true };

        readonly List<(Sound sound, Vehicle vehicle)> heard = new List<(Sound, Vehicle)>();
        Race race;
        Vehicle vehicle;

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
            TestScene.RestorePhysics();
        }

        [UnityTest]
        public IEnumerator Each_traffic_light_is_heard_once()
        {
            yield return Load(isStarted: false);
            for (var i = 0; i < 200 && !race.Clock.IsRunning; i++)
            {
                race.Step(Time.captureDeltaTime);
                yield return null;
            }
            yield return Drive(0.5f);
            Assert.That(Sounds(), Is.EqualTo(new[] { Sound.RedLight, Sound.RedLight, Sound.RedLight, Sound.GreenLight }));
        }

        [UnityTest]
        public IEnumerator A_Bump_is_heard_once_and_only_the_one_who_was_hit_swears()
        {
            yield return Load();
            var other = TestScene.Join();
            TestScene.PlaceOnRoad(race.Track, other, 60f, turnedBy: 90f);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.1f);
            yield return Drive(1.4f, FullThrottle);

            Assert.That(heard.Count(what => what.sound == Sound.HitVehicle), Is.EqualTo(1));
            Assert.That(heard.Where(what => what.sound == Sound.Swearing).Select(what => what.vehicle), Is.EqualTo(new[] { other }));
        }

        [UnityTest]
        public IEnumerator A_collision_in_a_step_that_only_corrects_a_prediction_is_not_heard()
        {
            yield return Load();
            var other = TestScene.Join();
            foreach (var each in new[] { vehicle, other }) each.GetComponent<BumpCounter>().IsStepRepeated = true;
            TestScene.PlaceOnRoad(race.Track, other, 60f, turnedBy: 90f);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.1f);
            yield return Drive(1.4f, FullThrottle);
            Assert.That(Sounds(), Has.None.EqualTo(Sound.HitVehicle));
            Assert.That(Sounds(), Does.Contain(Sound.Swearing), "they have touched");
        }

        [UnityTest]
        public IEnumerator A_Driver_who_is_ejected_screams_lands_with_a_thud_and_shakes_their_head()
        {
            yield return Load();
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.1f);
            vehicle.GetComponent<Ejection>().TryBegin(new Impact(0f, 30f));
            yield return Drive(4f);
            Assert.That(Sounds(), Is.EqualTo(new[] { Sound.Crash, Sound.Scream, Sound.Thud, Sound.HeadShake }));
        }

        [UnityTest]
        public IEnumerator A_Power_Up_is_heard_when_it_is_taken_and_when_it_is_used(
            [Values(PowerUp.Turbo, PowerUp.OilSlick, PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.ScareHorn)] PowerUp powerUp)
        {
            yield return Load();
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.5f);
            vehicle.GetComponent<PowerUps>().TryCollect(powerUp);
            yield return Drive(0.5f);
            yield return Drive(0.5f, UsesPowerUp);
            yield return Drive(0.2f);
            Assert.That(Sounds().Select(sound => sound.ToString()), Is.EqualTo(new[] { "Collect", powerUp.ToString() }));
        }

        [UnityTest]
        public IEnumerator The_magnet_is_heard_when_it_pulls()
        {
            yield return Load();
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            TestScene.PlaceOnRoad(race.Track, TestScene.Join(), 70f);
            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Magnet);
            yield return Drive(0.1f);
            yield return Drive(0.5f, UsesPowerUp);
            Assert.That(Sounds(), Is.EqualTo(new[] { Sound.Collect, Sound.Magnet }));
        }

        [UnityTest]
        public IEnumerator A_Swap_is_heard_from_both_who_swap_places([Values] bool isUser)
        {
            yield return Load();
            var other = TestScene.JoinFromElsewhere(race);
            var (user, ahead) = isUser ? (vehicle, other) : (other, vehicle);
            race.enabled = false;
            TestScene.PlaceOnRoad(race.Track, user, 5f);
            TestScene.PlaceOnRoad(race.Track, ahead, 20f);
            race.Step(TestScene.DeltaTime);
            yield return null;
            user.GetComponent<PowerUps>().TryCollect(PowerUp.Swap);
            for (var i = 0; i < 30; i++)
            {
                TestScene.Simulate(TestScene.DeltaTime, (user, new VehicleInput { UsePowerUp = i == 20 }), (ahead, default));
                race.Step(TestScene.DeltaTime);
                yield return null;
            }
            Assert.That(heard.Where(what => what.sound == Sound.Swap).Select(what => what.vehicle), Is.EquivalentTo(new[] { user, ahead }));
        }

        [UnityTest]
        public IEnumerator The_bees_are_heard_as_long_as_they_are_there_and_whoever_they_chase_swears()
        {
            yield return Load();
            var other = TestScene.Join();
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            TestScene.PlaceOnRoad(race.Track, other, 70f);
            race.Accept(other, new RaceProgress { CheckpointsPassed = 5 }, 1);
            vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.BeeSwarm);
            yield return DriveInRace(0.1f);
            yield return Drive(0.5f, UsesPowerUp);
            Assert.That(Sounds(), Is.EqualTo(new[] { Sound.Collect, Sound.BeeSwarm }));
            Assert.That(VolumeOf("Bees"), Is.Zero, "are still on their way");

            yield return Drive(2f);
            Assert.That(VolumeOf("Bees"), Is.GreaterThan(0.1f));
            Assert.That(heard.Where(what => what.sound == Sound.Swearing).Select(what => what.vehicle), Is.EqualTo(new[] { other }));
            yield return Drive(4f);
            Assert.That(VolumeOf("Bees"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator A_prediction_that_the_Host_takes_back_is_not_heard_again()
        {
            yield return Load();
            var powerUps = vehicle.GetComponent<PowerUps>();
            var carried = new PowerUpState { Carried = PowerUp.Turbo };
            var used = new PowerUpState { SecondsLeftOfTurbo = 2f };
            foreach (var state in new[] { carried, used, carried, used, used })
            {
                powerUps.Accept(state);
                yield return null;
            }
            Assert.That(Sounds(), Is.EqualTo(new[] { Sound.Collect, Sound.Turbo }));
        }

        [UnityTest]
        public IEnumerator Refuelling_is_heard_until_the_tank_is_full()
        {
            yield return Load(withRefuelling: true);
            var bay = race.Track.RefuellingBays[0];
            TestScene.Place(vehicle, bay.position + Vector3.up * TestScene.RideHeight, bay.rotation.eulerAngles.y);
            race.Accept(vehicle, new RaceProgress { FuelUsed = 0.4f }, 1);
            yield return DriveInRace(0.6f);
            Assert.That(VolumeOf("Refuelling"), Is.GreaterThan(0.1f));
            Assert.That(Sounds(), Is.Empty);

            yield return DriveInRace(2.5f);
            Assert.That(VolumeOf("Refuelling"), Is.Zero);
            Assert.That(Sounds(), Is.EqualTo(new[] { Sound.TankFull }));
        }

        [UnityTest]
        public IEnumerator Eight_engines_are_hardly_louder_than_one()
        {
            yield return Load();
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.6f, FullThrottle);
            var one = VolumeOf("Engine");
            Assert.That(one, Is.GreaterThan(0.2f));

            for (var i = 1; i < Race.StartPlaces; i++) TestScene.PlaceOnRoad(race.Track, TestScene.Join(), 50f + 8f * i);
            yield return null;
            var engines = Sources("Engine");
            Assert.That(engines.Length, Is.EqualTo(Race.StartPlaces));
            // Independent sounds add up as their squares do.
            var all = Mathf.Sqrt(engines.Sum(engine => engine.volume * engine.volume));
            Assert.That(all, Is.InRange(one, 1.4f * one));
            Assert.That(engines.Select(engine => engine.pitch).Distinct().Count(), Is.EqualTo(Race.StartPlaces), "none sounds like another");
        }

        [UnityTest]
        public IEnumerator A_Bumper_Car_hums_and_crackles_quietly_and_eight_are_hardly_louder_than_one()
        {
            var bumperCar = TestScene.ModelNamed("Bumper Car");
            yield return Load(model: bumperCar);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.6f);
            Assert.That(Sources("Engine"), Is.Empty);
            var crackling = VolumeOf("Lightning");
            Assert.That(crackling, Is.GreaterThan(0f), "while it stands");
            var pitch = Sources("Electric Motor").Single().pitch;
            yield return Drive(0.6f, FullThrottle);
            Assert.That(Sources("Electric Motor").Single().pitch, Is.GreaterThan(1.1f * pitch));
            Assert.That(VolumeOf("Lightning"), Is.GreaterThan(1.5f * crackling).And.LessThan(VolumeOf("Electric Motor") / 2f));

            var one = Volume();
            for (var i = 1; i < Race.StartPlaces; i++)
            {
                var other = TestScene.Join();
                other.Model = bumperCar;
                TestScene.PlaceOnRoad(race.Track, other, 50f + 8f * i);
            }
            yield return null;
            Assert.That(Sources("Electric Motor").Length, Is.EqualTo(Race.StartPlaces));
            Assert.That(Volume(), Is.InRange(one, 1.4f * one));

            // Independent sounds add up as their squares do.
            float Volume() => Mathf.Sqrt(Sources("Electric Motor").Concat(Sources("Lightning")).Sum(source => source.volume * source.volume));
        }

        [UnityTest]
        public IEnumerator A_tractor_chugs_and_eight_are_hardly_louder_than_one()
        {
            var tractor = TestScene.ModelNamed("Tractor");
            yield return Load(model: tractor);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.6f);
            Assert.That(Sources("Engine"), Is.Empty);
            var pitch = Sources("Tractor Engine").Single().pitch;
            yield return Drive(0.6f, FullThrottle);
            Assert.That(Sources("Tractor Engine").Single().pitch, Is.GreaterThan(1.1f * pitch));

            var one = VolumeOf("Tractor Engine");
            for (var i = 1; i < Race.StartPlaces; i++)
            {
                var other = TestScene.Join();
                other.Model = tractor;
                TestScene.PlaceOnRoad(race.Track, other, 50f + 8f * i);
            }
            yield return null;
            var engines = Sources("Tractor Engine");
            Assert.That(engines.Length, Is.EqualTo(Race.StartPlaces));
            // Independent sounds add up as their squares do.
            Assert.That(Mathf.Sqrt(engines.Sum(engine => engine.volume * engine.volume)), Is.InRange(one, 1.4f * one));
            Assert.That(engines.Select(engine => engine.pitch).Distinct().Count(), Is.EqualTo(Race.StartPlaces), "none sounds like another");
        }

        [UnityTest]
        public IEnumerator An_ice_cream_van_plays_its_jingle_as_long_as_it_has_a_Turbo_and_nobody_else_does()
        {
            yield return Load(model: TestScene.ModelNamed("Ice Cream Van"));
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.3f, FullThrottle);
            Assert.That(VolumeOfJingle(), Is.Zero);
            yield return UseTurbo(vehicle);
            yield return Drive(0.5f, FullThrottle);
            Assert.That(VolumeOfJingle(), Is.GreaterThan(0.1f));
            yield return Drive(2.5f, FullThrottle);
            Assert.That(VolumeOfJingle(), Is.Zero);

            var other = TestScene.Join();
            TestScene.PlaceOnRoad(race.Track, other, 50f);
            yield return UseTurbo(other);
            yield return Drive(0.5f);
            Assert.That(other.GetComponent<PowerUps>().State.HasTurbo, Is.True);
            Assert.That(VolumeOfJingle(), Is.Zero);
        }

        [UnityTest]
        public IEnumerator Several_ice_cream_vans_play_one_jingle_together()
        {
            var van = TestScene.ModelNamed("Ice Cream Van");
            yield return Load(model: van);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            for (var i = 1; i < Race.StartPlaces; i++)
            {
                var other = TestScene.Join();
                other.Model = van;
                TestScene.PlaceOnRoad(race.Track, other, 50f + 8f * i);
            }
            yield return UseTurbo(vehicle);
            yield return Drive(0.5f);
            var one = VolumeOfJingle();
            foreach (var other in race.Standings.Where(other => other != vehicle).ToArray())
            {
                yield return UseTurbo(other);
                yield return Drive(0.1f);
            }
            Assert.That(race.Standings.Count(other => other.GetComponent<PowerUps>().State.HasTurbo), Is.GreaterThan(5));
            Assert.That(VolumeOfJingle(), Is.EqualTo(one).Within(0.02f), "and no louder than one");
        }

        [UnityTest]
        public IEnumerator A_fire_engine_has_a_siren_as_long_as_its_Turbo_lasts_and_eight_are_no_louder_than_one()
        {
            var fireEngine = TestScene.ModelNamed("Fire Engine");
            yield return Load(model: fireEngine);
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(0.6f, FullThrottle);
            Assert.That(VolumeOf("Siren"), Is.Zero);
            yield return UseTurbo();
            var one = VolumeOf("Siren");
            Assert.That(one, Is.GreaterThan(0.1f));
            Assert.That(Sources("Siren").Single().time, Is.LessThan(0.6f), "from its first note");
            yield return Drive(3f, FullThrottle);
            Assert.That(VolumeOf("Siren"), Is.Zero);

            for (var i = 1; i < Race.StartPlaces; i++)
            {
                var other = TestScene.Join();
                other.Model = fireEngine;
                TestScene.PlaceOnRoad(race.Track, other, 50f + 8f * i);
                // It has joined after the start.
                other.IsHeld = false;
                other.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            }
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            foreach (var other in race.Standings.Where(each => each != vehicle)) TestScene.Simulate(0.1f, (other, UsesPowerUp));
            yield return UseTurbo();
            Assert.That(race.Standings.Count(each => each.GetComponent<PowerUps>().State.HasTurbo), Is.EqualTo(Race.StartPlaces));
            Assert.That(VolumeOf("Siren"), Is.EqualTo(one).Within(0.01f), "together, and in time with each other");

            IEnumerator UseTurbo()
            {
                vehicle.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
                yield return Drive(0.1f, UsesPowerUp);
                yield return Drive(0.3f, FullThrottle);
            }
        }

        [UnityTest]
        public IEnumerator An_engine_turns_faster_when_the_Vehicle_accelerates()
        {
            yield return Load();
            TestScene.PlaceOnRoad(race.Track, vehicle, 50f);
            yield return Drive(1f);
            var idle = Sources("Engine").Single().pitch;
            yield return Drive(0.5f, FullThrottle);
            Assert.That(Sources("Engine").Single().pitch, Is.GreaterThan(1.2f * idle));
        }

        [UnityTest]
        public IEnumerator The_wheels_sound_like_what_they_roll_on(
            [Values("RaceCircuit", "City", "Desert", "Beach", "Mountains", "Forest", "PirateHarbour")] string scene)
        {
            yield return Load(scene);
            var wheels = Object.FindAnyObjectByType<WheelSounds>();
            var land = scene switch
            {
                "RaceCircuit" or "Forest" => WheelGround.Grass,
                "City" => WheelGround.Paving,
                "Mountains" => WheelGround.Gravel,
                _ => WheelGround.Sand
            };
            yield return Roll(50f, beside: 0f);
            AssertOnlyHeard(wheels, scene is "Beach" or "Forest" ? WheelGround.Gravel : WheelGround.Asphalt);
            yield return Roll(50f, beside: race.Track.RoadWidth / 2f + 4f);
            AssertOnlyHeard(wheels, land);
        }

        [UnityTest]
        public IEnumerator The_wheels_clatter_on_the_Pier_splash_in_a_Puddle_and_crunch_in_the_snow()
        {
            yield return Load("Beach");
            var pier = Enumerable.Range(0, race.Track.CentreLine.Count).Where(race.Track.IsPlanked).ToArray();
            yield return Roll(pier[pier.Length / 2] * race.Track.Length / race.Track.CentreLine.Count, beside: 0f);
            AssertOnlyHeard(Object.FindAnyObjectByType<WheelSounds>(), WheelGround.Wood);

            var puddle = race.Track.Puddles[0];
            yield return Roll(puddle.metres - 1f, puddle.beside);
            Assert.That(Object.FindAnyObjectByType<WheelSounds>().VolumeOn(WheelGround.Water), Is.GreaterThan(0.05f));

            yield return Load("Mountains");
            var highest = Enumerable.Range(0, race.Track.CentreLine.Count).Where(i => !race.Track.IsCovered(i))
                .OrderByDescending(i => race.Track.CentreLine[i].y).First();
            yield return Roll(highest * race.Track.Length / race.Track.CentreLine.Count, beside: race.Track.RoadWidth / 2f + 3f);
            AssertOnlyHeard(Object.FindAnyObjectByType<WheelSounds>(), WheelGround.Snow);
        }

        [UnityTest]
        public IEnumerator Tyres_squeal_only_when_they_slide()
        {
            yield return Load();
            var wheels = Object.FindAnyObjectByType<WheelSounds>();
            yield return Roll(50f, beside: 0f);
            Assert.That(wheels.VolumeOfSquealing, Is.Zero);
            vehicle.GetComponent<Rigidbody>().linearVelocity = vehicle.transform.forward * 18f;
            yield return Drive(0.6f, new VehicleInput { Throttle = 1f, Steer = 1f, Handbrake = true });
            Assert.That(wheels.VolumeOfSquealing, Is.GreaterThan(0.05f));
        }

        [UnityTest]
        public IEnumerator Every_Setting_has_a_tune_of_its_own_and_so_have_the_bumper_car_rink_and_the_stadium()
        {
            var tunes = new List<string>();
            foreach (var scene in new[] { "RaceCircuit", "City", "Desert", "Beach", "Mountains", "Forest", "PirateHarbour", "BumperCarRink", "Stadium", "Menu" })
            {
                yield return TestScene.Load(scene);
                var source = Object.FindAnyObjectByType<Music>().GetComponent<AudioSource>();
                Assert.That(source.loop && source.playOnAwake && source.volume > 0f, Is.True, scene);
                tunes.Add(source.clip.name);
            }
            Assert.That(tunes, Is.Unique);
        }

        static void AssertOnlyHeard(WheelSounds wheels, WheelGround ground)
        {
            foreach (WheelGround other in System.Enum.GetValues(typeof(WheelGround)))
                Assert.That(wheels.VolumeOn(other), other == ground ? Is.GreaterThan(0.1f) : (NUnit.Framework.Constraints.IResolveConstraint)Is.Zero, other.ToString());
        }

        static AudioSource[] Sources(string clip) =>
            Object.FindAnyObjectByType<Loudspeaker>().GetComponents<AudioSource>().Where(source => source.clip && source.clip.name == clip).ToArray();

        static float VolumeOf(string clip) => Sources(clip).Single().volume;

        /// <summary>However many play it.</summary>
        static float VolumeOfJingle() => Sources("Ice Cream Jingle").Where(source => source.isPlaying).Sum(source => source.volume);

        Sound[] Sounds() => heard.Select(what => what.sound).ToArray();

        /// <summary>One Player is there, and everything after that is written down.</summary>
        IEnumerator Load(string scene = "RaceCircuit", bool isStarted = true, bool withRefuelling = false, VehicleModel model = null)
        {
            yield return TestScene.Load(scene, withRefuelling: withRefuelling);
            TestScene.LeaveOutPowerUpCrates();
            race = Object.FindAnyObjectByType<Race>();
            vehicle = TestScene.Join();
            if (model) vehicle.Model = model;
            if (isStarted) TestScene.StartRace(race);
            race.enabled = false;
            Time.captureDeltaTime = 0.05f;
            yield return null;
            heard.Clear();
            Object.FindAnyObjectByType<Loudspeaker>().Played += (sound, by) => heard.Add((sound, by));
        }

        IEnumerator UseTurbo(Vehicle user)
        {
            // Whoever has joined after the start is not let go by the Race, which stands still here.
            user.IsHeld = false;
            user.GetComponent<PowerUps>().TryCollect(PowerUp.Turbo);
            TestScene.Simulate(Time.captureDeltaTime, race.Standings.Select(each => (each, each == user ? UsesPowerUp : default)).ToArray());
            yield return null;
        }

        /// <summary>Straight on at some speed, long enough to be heard.</summary>
        IEnumerator Roll(float metres, float beside)
        {
            var pose = race.Track.PoseAt(metres, beside);
            var height = Ground.At(pose.position + Vector3.up * 2f)?.point.y ?? pose.position.y;
            TestScene.Place(vehicle, new Vector3(pose.position.x, height + TestScene.RideHeight, pose.position.z), pose.rotation.eulerAngles.y);
            vehicle.GetComponent<Rigidbody>().linearVelocity = pose.forward * 7f;
            yield return Drive(0.3f, new VehicleInput { Throttle = 0.4f });
        }

        IEnumerator Drive(float seconds, VehicleInput input = default)
        {
            for (var time = 0f; time < seconds; time += Time.captureDeltaTime)
            {
                TestScene.Simulate(Time.captureDeltaTime, race.Standings.Select(each => (each, each == vehicle ? input : default)).ToArray());
                yield return null;
            }
        }

        IEnumerator DriveInRace(float seconds)
        {
            for (var time = 0f; time < seconds; time += Time.captureDeltaTime)
            {
                race.Step(Time.captureDeltaTime);
                yield return Drive(Time.captureDeltaTime / 2f);
            }
        }
    }
}
