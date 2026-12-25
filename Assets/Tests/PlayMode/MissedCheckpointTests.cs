using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>How Players find back to a Checkpoint that they have missed.</summary>
    public class MissedCheckpointTests
    {
        Track track;
        Race race;

        static CheckpointGuide[] Guides => Object.FindObjectsByType<CheckpointGuide>();

        [UnitySetUp]
        public IEnumerator LoadRaceCircuit()
        {
            yield return TestScene.Load("RaceCircuit");
            track = Object.FindAnyObjectByType<Track>();
            race = Object.FindAnyObjectByType<Race>();
        }

        [TearDown]
        public void RestorePhysics() => TestScene.RestorePhysics();

        [UnityTest]
        public IEnumerator An_arch_stands_over_the_missed_Checkpoint_until_it_has_been_passed([Values(2, 6, 10, 15)] int checkpoint)
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            PassUpTo(checkpoint, vehicle);
            yield return null;
            Assert.That(Guides, Is.Empty);

            Miss(checkpoint, vehicle);
            yield return null;
            var guide = Guides.Single();
            Assert.That(guide.Checkpoint, Is.EqualTo(checkpoint));
            var missed = track.Checkpoints[checkpoint];
            var arch = guide.transform.Find("Arch").GetComponent<Renderer>().bounds;
            Assert.That(Vector3.ProjectOnPlane(arch.center - missed.Position, Vector3.up).magnitude, Is.LessThan(2f));
            Assert.That(arch.max.y, Is.GreaterThan(missed.Position.y + 4f), "Vehicles fit through");
            Assert.That(Vector3.ProjectOnPlane(arch.size, Vector3.up).magnitude, Is.GreaterThan(track.RoadWidth), "spans the road");

            Pass(checkpoint, vehicle);
            yield return null;
            Assert.That(Guides, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Whoever_drives_back_through_the_missed_Checkpoint_can_turn_around_and_drive_on()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            PassUpTo(3, vehicle);
            Miss(3, vehicle);

            var missed = track.Checkpoints[3];
            Put(vehicle, missed, metresPast: 2f);
            yield return null;
            Assert.That(Guides.Length, Is.EqualTo(1));
            Put(vehicle, missed, metresPast: -2f);
            yield return null;
            Assert.That(Guides, Is.Empty);

            Put(vehicle, missed, metresPast: 2f);
            Pass(4, vehicle);
            yield return null;
            Assert.That(Guides, Is.Empty);
            Assert.That(race.DueCheckpointOf(vehicle), Is.EqualTo(6), "one more may be left out");
        }

        [UnityTest]
        public IEnumerator An_arch_stands_over_the_start_and_finish_line_too()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            PassUpTo(track.Checkpoints.Count, vehicle);
            Miss(0, vehicle);
            yield return null;
            Assert.That(Guides.Single().Checkpoint, Is.EqualTo(0));

            Pass(0, vehicle);
            yield return null;
            Assert.That(Guides, Is.Empty);
        }

        [UnityTest]
        public IEnumerator An_arrow_above_the_Vehicle_points_to_the_Checkpoint_from_either_side()
        {
            var vehicle = TestScene.Join();
            TestScene.StartRace(race);
            PassUpTo(3, vehicle);
            Miss(3, vehicle);
            var missed = track.Checkpoints[3];

            Put(vehicle, missed, metresPast: 30f);
            yield return null;
            var arrow = Guides.Single().transform.Find("Arrow");
            Assert.That(Vector3.Distance(arrow.position, vehicle.transform.position), Is.LessThan(5f));
            Assert.That(Vector3.Angle(arrow.forward, -missed.Forward), Is.LessThan(5f), "back");

            // Across the grass, so that it doesn't pass through on the way.
            Put(vehicle, missed, metresPast: 30f, metresAbove: 50f);
            Put(vehicle, missed, metresPast: -8f, metresAbove: 50f);
            Put(vehicle, missed, metresPast: -8f);
            yield return null;
            Assert.That(Vector3.Angle(arrow.forward, missed.Forward), Is.LessThan(5f), "through it");
        }

        [UnityTest]
        public IEnumerator Players_who_missed_the_same_Checkpoint_get_signs_of_their_own_side_by_side()
        {
            var first = TestScene.Join();
            var second = TestScene.Join();
            TestScene.StartRace(race);
            foreach (var vehicle in new[] { first, second })
            {
                PassUpTo(3, vehicle);
                Miss(3, vehicle);
            }
            yield return null;

            var signs = Guides.Select(guide => guide.transform.Find("Sign")).ToArray();
            Assert.That(signs.Length, Is.EqualTo(2));
            Assert.That(Vector3.Distance(signs[0].position, signs[1].position), Is.GreaterThan(3f));
            var symbols = signs.Select(SymbolOn).ToArray();
            Assert.That(symbols, Is.EquivalentTo(new[] { first, second }.Select(vehicle => vehicle.GetComponent<MarkerBearer>().Marker.Symbol)));
        }

        [UnityTest]
        public IEnumerator Nobody_is_led_back_for_a_Bot()
        {
            TestScene.Join();
            var other = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            other.GetComponent<PlayerControls>().enabled = false;
            race.Enter(other);
            TestScene.StartRace(race);
            PassUpTo(3, other);
            Miss(3, other);
            yield return null;
            Assert.That(race.ProgressOf(other).HasMissedCheckpoint, Is.True);
            Assert.That(Guides, Is.Empty);
        }

        static Texture SymbolOn(Transform sign)
        {
            var properties = new MaterialPropertyBlock();
            sign.Find("Symbol").GetComponent<Renderer>().GetPropertyBlock(properties);
            return properties.GetTexture("_BaseMap");
        }

        /// <summary>Leaves out the one right before it, which is still forgiven.</summary>
        void PassUpTo(int checkpoint, Vehicle vehicle)
        {
            for (var i = 0; i < checkpoint - 1; i++) Pass(i, vehicle);
        }

        void Pass(int checkpoint, Vehicle vehicle)
        {
            Put(vehicle, track.Checkpoints[checkpoint], -1f, metresAbove: 50f);
            Put(vehicle, track.Checkpoints[checkpoint], -1f);
            Put(vehicle, track.Checkpoints[checkpoint], 1f);
        }

        /// <summary>Passes the one after it instead. It is the second one left out.</summary>
        void Miss(int checkpoint, Vehicle vehicle)
        {
            Pass(checkpoint + 1, vehicle);
            Assert.That(race.ProgressOf(vehicle).HasMissedCheckpoint, Is.True);
        }

        void Put(Vehicle vehicle, Checkpoint place, float metresPast, float metresAbove = 0.75f)
        {
            TestScene.Place(vehicle, place.Position + place.Forward * metresPast + Vector3.up * metresAbove, 0f);
            race.Step(TestScene.DeltaTime);
        }
    }
}
