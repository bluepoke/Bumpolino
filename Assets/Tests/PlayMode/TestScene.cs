using System.Collections;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Bumpolino.Tests
{
    /// <summary>A scene with physics that only move on when a test says so, faster than real time.</summary>
    static class TestScene
    {
        public const float DeltaTime = 1f / 60f;

        /// <summary>Room in the test area to drive in every direction.</summary>
        public static readonly Vector3 OpenGround = new Vector3(-25f, 0.75f, -8f);

        public static IEnumerator Load(string scene = "TestArea")
        {
            yield return SceneManager.LoadSceneAsync(scene);
            Physics.simulationMode = SimulationMode.Script;
        }

        public static void RestorePhysics() => Physics.simulationMode = SimulationMode.FixedUpdate;

        /// <summary>The only Vehicle in the scene, ignoring the keyboard and gamepads.</summary>
        public static Vehicle FindVehicle()
        {
            var vehicle = Object.FindAnyObjectByType<Vehicle>();
            vehicle.GetComponent<PlayerControls>().enabled = false;
            return vehicle;
        }

        /// <summary>A Vehicle in the Race that only moves when a test says so.</summary>
        public static Vehicle Join()
        {
            var vehicle = Object.FindAnyObjectByType<LocalPlayers>().Join(new ScriptedControls());
            vehicle.GetComponent<PlayerControls>().enabled = false;
            return vehicle;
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

        /// <summary>The text of a label on the screen, empty if it is hidden.</summary>
        public static string Shown(string label) =>
            Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q<Label>(label) is { resolvedStyle: { display: DisplayStyle.Flex } } shown ? shown.text : "";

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
