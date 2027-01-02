using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>A scene with physics that only move on when a test says so, faster than real time.</summary>
    static class TestScene
    {
        public const float DeltaTime = 1f / 60f;

        /// <summary>The names of all Vehicle Models.</summary>
        public static readonly string[] VehicleModels = { "Buggy", "Mini", "Pickup", "Sports Car", "Bumper Car", "Tractor", "Ice Cream Van", "Fire Engine" };

        /// <summary>Room in the test area to drive in every direction.</summary>
        public static readonly Vector3 OpenGround = new Vector3(-25f, 0.75f, -8f);

        public static IEnumerator Load(string scene = "TestArea", bool withObstacles = false, bool withRefuelling = false)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            Physics.simulationMode = SimulationMode.Script;
            LeaveOutBots();
            if (Object.FindAnyObjectByType<Race>() is { } race) race.HasRefuelling = withRefuelling;
            // Most tests are about something else that they would get in the way of.
            if (withObstacles) yield break;
            foreach (var root in new[] { "Obstacles", "Scenery" })
                if (GameObject.Find(root) is { } inTheWay) inTheWay.SetActive(false);
        }

        /// <summary>Only those take part who are let in by a test.</summary>
        public static void LeaveOutBots()
        {
            foreach (var bots in Object.FindObjectsByType<Bots>()) bots.enabled = false;
        }

        /// <summary>Nobody finds a Power-Up by chance or takes a detour for one.</summary>
        public static void LeaveOutPowerUpCrates()
        {
            foreach (var crate in Object.FindObjectsByType<PowerUpCrate>()) crate.gameObject.SetActive(false);
        }

        public static void RestorePhysics() => Physics.simulationMode = SimulationMode.FixedUpdate;

        public static VehicleModel ModelNamed(string name) => AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{name}.asset");

        /// <summary>The only Vehicle in the scene, ignoring the keyboard and gamepads.</summary>
        public static Vehicle FindVehicle()
        {
            var vehicle = Object.FindAnyObjectByType<Vehicle>();
            vehicle.GetComponent<PlayerControls>().enabled = false;
            return vehicle;
        }

        /// <summary>A Vehicle in the Race that only moves when a test says so.</summary>
        public static Vehicle Join(string name = "")
        {
            var vehicle = Object.FindAnyObjectByType<LocalPlayers>().Join(new ScriptedControls(), name: name);
            vehicle.GetComponent<PlayerControls>().enabled = false;
            return vehicle;
        }

        /// <summary>One in the Race that no Player on this PC drives.</summary>
        /// <param name="playerNumber">None for a Bot.</param>
        /// <param name="pc">On which this Player sits.</param>
        public static Vehicle JoinFromElsewhere(Contest race, int? playerNumber = null, int pc = 0, string name = "")
        {
            var vehicle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            vehicle.GetComponent<PlayerControls>().enabled = false;
            race.Enter(vehicle, playerNumber: playerNumber, pc: pc, name: name);
            return vehicle;
        }

        /// <summary>Lets the start pass, including the moment for a Start Boost.</summary>
        public static void StartRace(Contest race)
        {
            WaitForGreen(race);
            race.Step(1f);
        }

        /// <summary>Lets the time until the green light pass.</summary>
        public static void WaitForGreen(Contest race)
        {
            while (!race.Clock.IsRunning) race.Step(0.5f);
        }

        /// <summary>m from the ground to the middle of a Vehicle at rest.</summary>
        public const float RideHeight = 0.75f;

        /// <summary>Puts a Vehicle in the middle of the road at rest.</summary>
        /// <param name="height">m above the road.</param>
        /// <param name="turnedBy">Degrees from the way the road leads.</param>
        public static void PlaceOnRoad(Track track, Vehicle vehicle, float metres, float height = 0f, float turnedBy = 0f)
        {
            var pose = track.PoseAt(metres, 0f);
            Place(vehicle, pose.position + Vector3.up * (RideHeight + height), pose.rotation.eulerAngles.y + turnedBy);
        }

        /// <summary>
        /// Carries them along the middle of the road to the finish line, one after the other, and a little beyond it. Hardly any
        /// time passes meanwhile.
        /// </summary>
        public static void DriveLap(Race race, params Vehicle[] vehicles)
        {
            foreach (var vehicle in vehicles)
            {
                Drive(race, vehicle, -2, race.Track.CentreLine.Count + 3);
                Assert.That(race.ProgressOf(vehicle).CheckpointsPassed % race.Track.Checkpoints.Count, Is.EqualTo(1), "over the finish line");
            }
        }

        /// <summary>Carries it along the middle of the road.</summary>
        /// <param name="from">Point of the middle of the road. Negative before the start line.</param>
        public static void Drive(Race race, Vehicle vehicle, int from, int to)
        {
            var count = race.Track.CentreLine.Count;
            for (var i = from; i <= to; i += 2)
            {
                PlaceOnRoad(race.Track, vehicle, (i + count) % count);
                race.Step(0.0001f);
            }
        }

        /// <summary>Puts a Vehicle into a crate over and over again.</summary>
        /// <returns>What it has found, one after the other.</returns>
        public static IReadOnlyList<PowerUp> FoundIn(PowerUpCrate crate, Vehicle vehicle, int times)
        {
            var powerUps = vehicle.GetComponent<PowerUps>();
            var found = new List<PowerUp>();
            for (var i = 0; i < times; i++)
            {
                for (var seconds = 0f; !crate.IsThere && seconds < 20f; seconds += DeltaTime) crate.Step(DeltaTime);
                // Finds its first place.
                crate.Step(DeltaTime);
                powerUps.Accept(default);
                Place(vehicle, crate.transform.position, heading: 0f);
                crate.Step(DeltaTime);
                Assert.That(powerUps.State.Carried, Is.Not.EqualTo(PowerUp.None));
                found.Add(powerUps.State.Carried);
            }
            return found;
        }

        /// <summary>Puts it there at rest.</summary>
        public static void Place(Component thing, Vector3 position, float heading)
        {
            var body = thing.GetComponent<Rigidbody>();
            body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, heading, 0f));
            body.position = position;
            body.rotation = Quaternion.Euler(0f, heading, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        /// <summary>Whether this PC remembers what happens for the Highlights. It has its own dust and sparks for them then.</summary>
        public static bool AreHighlightsRecorded => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Any(thing => thing.name == "Particles of Highlights");

        /// <summary>Neither it nor anything around it is hidden.</summary>
        public static bool IsShown(VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        public static VisualElement Screen => Object.FindAnyObjectByType<UIDocument>().rootVisualElement;

        /// <summary>The texts of all labels of a kind on the screen, from first to last.</summary>
        public static string[] AllShown(string label) =>
            Screen.Query<Label>(label).Where(IsShown).ToList().Select(shown => shown.text).ToArray();

        /// <summary>The caption of the tile or the line of the menu that is selected. Null if none is.</summary>
        public static string Selected => Screen.Query(className: "selected").Where(entry => IsShown(entry) && entry.Q<Label>("caption") != null).First()?.Q<Label>("caption").text;

        /// <summary>The rows of the result list.</summary>
        public static string[] Results() =>
            Screen.Query("result").ToList().Select(row => string.Join(", ", row.Query<Label>().ToList().Select(part => part.text))).ToArray();

        /// <summary>How many elements of a kind on the screen have this style.</summary>
        public static int CountShown(string name, string style) =>
            Screen.Query(name, style).ToList().Count(IsShown);

        /// <summary>The text of a label on the screen, empty if it is hidden.</summary>
        public static string Shown(string label) =>
            Screen.Q<Label>(label) is { } found && IsShown(found) ? found.text : "";

        public static void Simulate(float seconds, params (Vehicle vehicle, VehicleInput input)[] driven)
        {
            for (var step = 0; step < Mathf.RoundToInt(seconds / DeltaTime); step++)
            {
                foreach (var (vehicle, input) in driven) vehicle.Step(input, DeltaTime);
                Physics.Simulate(DeltaTime);
            }
        }
    }
}
