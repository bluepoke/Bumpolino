using System.Collections;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>
    /// Plays the test area with a virtual gamepad and keyboard. The Vehicle starts facing the right
    /// edge of the screen.
    /// </summary>
    public class PlayerControlsTests
    {
        readonly InputTestFixture devices = new InputTestFixture();
        Gamepad gamepad;
        Keyboard keyboard;
        Vehicle vehicle;
        PlayerControls controls;
        Vector3 start;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            devices.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("TestArea");
            vehicle = Object.FindAnyObjectByType<Vehicle>();
            controls = vehicle.GetComponent<PlayerControls>();
            yield return new WaitForFixedUpdate();
            start = vehicle.transform.position;
        }

        [TearDown]
        public void RemoveDevices() => devices.TearDown();

        [UnityTest]
        public IEnumerator Starts_with_steering_relative_to_the_Vehicle()
        {
            Assert.That(controls.SteeringMode, Is.EqualTo(SteeringMode.VehicleRelative));
            yield break;
        }

        [UnityTest]
        public IEnumerator Gamepad_steers_relative_to_the_Vehicle()
        {
            devices.Set(gamepad.rightTrigger, 1f);
            devices.Set(gamepad.leftStick, Vector2.right);
            yield return new WaitForSeconds(1f);

            Assert.That(Heading(), Is.InRange(120f, 270f), "turned right, down the screen");
        }

        [UnityTest]
        public IEnumerator Keyboard_steers_relative_to_the_Vehicle()
        {
            devices.Press(keyboard.upArrowKey);
            yield return null;
            devices.Press(keyboard.leftArrowKey);
            yield return new WaitForSeconds(0.7f);

            Assert.That(Mathf.DeltaAngle(90f, Heading()), Is.LessThan(-30f), "turned left, up the screen");
        }

        [UnityTest]
        public IEnumerator Gamepad_steers_relative_to_the_screen()
        {
            devices.PressAndRelease(gamepad.buttonNorth);
            devices.Set(gamepad.leftStick, Vector2.up);
            yield return new WaitForSeconds(1.3f);

            Assert.That(Mathf.DeltaAngle(0f, Heading()), Is.EqualTo(0f).Within(15f), "faces up the screen");
            Assert.That(vehicle.transform.position.z, Is.GreaterThan(start.z + 4f));
        }

        [UnityTest]
        public IEnumerator Keyboard_steers_relative_to_the_screen_and_turns_around()
        {
            devices.PressAndRelease(keyboard.tKey);
            devices.Press(keyboard.aKey);
            yield return new WaitForSeconds(2f);

            Assert.That(Mathf.DeltaAngle(270f, Heading()), Is.EqualTo(0f).Within(15f), "faces left");
        }

        [UnityTest]
        public IEnumerator Can_reverse_in_both_steering_modes([Values] bool screenRelative)
        {
            if (screenRelative) devices.PressAndRelease(gamepad.buttonNorth);
            devices.Set(gamepad.leftTrigger, 1f);
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicle.transform.position.x, Is.LessThan(start.x - 1f));
        }

        [UnityTest]
        public IEnumerator Keyboard_can_reverse_in_both_steering_modes([Values] bool screenRelative)
        {
            if (screenRelative) devices.PressAndRelease(keyboard.tKey);
            devices.Press(screenRelative ? keyboard.spaceKey : keyboard.sKey);
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicle.transform.position.x, Is.LessThan(start.x - 1f));
        }

        [UnityTest]
        public IEnumerator A_finger_resting_on_the_brake_trigger_does_not_brake()
        {
            devices.Set(gamepad.leftTrigger, 0.05f);
            yield return null;
            devices.Set(gamepad.rightTrigger, 1f);
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicle.transform.position.x, Is.GreaterThan(start.x + 2f));
        }

        [UnityTest]
        public IEnumerator Steering_relative_to_the_screen_gets_away_from_a_wall_without_the_brake([Values(180f, 90f)] float stickAngle)
        {
            var body = vehicle.GetComponent<Rigidbody>();
            body.position = GameObject.Find("Fence East").transform.position + Vector3.left * 2.45f;
            devices.PressAndRelease(gamepad.buttonNorth);
            yield return new WaitForSeconds(0.3f);
            var atTheWall = body.position;
            var wanted = Quaternion.Euler(0f, 0f, stickAngle) * Vector3.right;
            devices.Set(gamepad.leftStick, (Vector2)wanted);
            yield return new WaitForSeconds(2.5f);

            var travelled = vehicle.transform.position - atTheWall;
            Assert.That(Vector3.Dot(travelled, new Vector3(wanted.x, 0f, wanted.y)), Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator Switching_twice_returns_to_the_first_steering_mode()
        {
            devices.PressAndRelease(gamepad.buttonNorth);
            yield return null;
            Assert.That(controls.SteeringMode, Is.EqualTo(SteeringMode.ScreenRelative));

            devices.PressAndRelease(keyboard.tKey);
            yield return null;
            Assert.That(controls.SteeringMode, Is.EqualTo(SteeringMode.VehicleRelative));
        }

        float Heading() => vehicle.transform.eulerAngles.y;
    }
}
