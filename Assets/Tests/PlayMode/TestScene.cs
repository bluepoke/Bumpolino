using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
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
        public static Vehicle JoinFromElsewhere(Contest race)
        {
            var vehicle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Vehicle>("Assets/Prefabs/Vehicle.prefab"));
            vehicle.GetComponent<PlayerControls>().enabled = false;
            race.Enter(vehicle);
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
