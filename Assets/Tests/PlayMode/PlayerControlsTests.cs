using System.Collections;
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
        Vector3 start;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            devices.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("TestArea");
            vehicle = Object.FindAnyObjectByType<Vehicle>();
            yield return new WaitForFixedUpdate();
            start = vehicle.transform.position;
        }

        [TearDown]
        public void RemoveDevices() => devices.TearDown();

        [UnityTest]
        public IEnumerator Steers_with_the_gamepad()
        {
            devices.Set(gamepad.rightTrigger, 1f);
            devices.Set(gamepad.leftStick, Vector2.right);
            yield return new WaitForSeconds(1f);

            Assert.That(Heading(), Is.InRange(120f, 270f), "turned right, down the screen");
        }

        [UnityTest]
        public IEnumerator Steers_with_the_keyboard()
        {
            devices.Press(keyboard.upArrowKey);
            yield return null;
            devices.Press(keyboard.leftArrowKey);
            yield return new WaitForSeconds(0.7f);

            Assert.That(Mathf.DeltaAngle(90f, Heading()), Is.LessThan(-30f), "turned left, up the screen");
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
        public IEnumerator Brakes_and_reverses_with_the_left_trigger()
        {
            devices.Set(gamepad.leftTrigger, 1f);
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicle.transform.position.x, Is.LessThan(start.x - 1f));
        }

        [UnityTest]
        public IEnumerator Brakes_and_reverses_with_the_keyboard()
        {
            devices.Press(keyboard.sKey);
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicle.transform.position.x, Is.LessThan(start.x - 1f));
        }

        [UnityTest]
        public IEnumerator Pulls_the_handbrake([Values] bool withKeyboard)
        {
            devices.Set(gamepad.rightTrigger, 1f);
            yield return new WaitForSeconds(0.5f);
            devices.Press(withKeyboard ? keyboard.spaceKey : gamepad.buttonWest);
            // Long enough even if a slow frame has let it become faster before.
            yield return new WaitForSeconds(2.5f);

            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(0f).Within(0.2f), "stands still although the Player accelerates");
        }

        float Heading() => vehicle.transform.eulerAngles.y;
    }
}
