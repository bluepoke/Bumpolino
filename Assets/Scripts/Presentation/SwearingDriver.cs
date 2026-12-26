using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the Driver shake a fist out of the side window and swear whenever the Vehicle is Bumped.</summary>
    [RequireComponent(typeof(BumpCounter), typeof(Ejection), typeof(Vehicle))]
    public sealed class SwearingDriver : MonoBehaviour
    {
        const float SecondsOfSwearing = 1.6f;
        const float SecondsToRaiseArm = 0.15f;
        const float ShakesPerSecond = 5f;
        const float ShakeAngle = 16f;
        const float RestingArmSize = 0.6f;
        const float BubbleHeight = 2f;
        const float BubbleAbove = 2.6f;

        [SerializeField, Tooltip("Turns at the shoulder. Hangs down inside the Vehicle while at rest")] Transform arm;
        [SerializeField, Tooltip("Degrees around the forward axis from hanging down to fully raised")] float raisedAngle = -125f;
        [SerializeField] Transform bubble;

        BumpCounter bumps;
        Ejection ejection;
        Vehicle vehicle;
        int bumpsShown;
        float secondsLeft;

        public bool IsSwearing => secondsLeft > 0f;

        void Awake()
        {
            bumps = GetComponent<BumpCounter>();
            ejection = GetComponent<Ejection>();
            vehicle = GetComponent<Vehicle>();
        }

        void LateUpdate()
        {
            secondsLeft = Mathf.Max(0f, secondsLeft - Time.deltaTime);
            if (bumps.BumpsSeenHere != bumpsShown)
                // An arm that is raised already stays up.
                secondsLeft = IsSwearing ? SecondsOfSwearing - SecondsToRaiseArm : SecondsOfSwearing;
            bumpsShown = bumps.BumpsSeenHere;
            if (ejection.State.IsDriverOut) secondsLeft = 0f;
            Show();
        }

        void Show()
        {
            var passed = SecondsOfSwearing - secondsLeft;
            var raised = Mathf.SmoothStep(0f, 1f, Mathf.Min(passed, secondsLeft) / SecondsToRaiseArm);
            var shake = Mathf.Sin(passed * ShakesPerSecond * 2f * Mathf.PI) * ShakeAngle;
            arm.localRotation = Quaternion.Euler(0f, 0f, raised * (raisedAngle + shake));
            // A full-size arm would stick out through the floor while it hangs down.
            arm.localScale = Vector3.one * Mathf.Lerp(RestingArmSize, 1f, raised);

            bubble.gameObject.SetActive(IsSwearing);
            if (!IsSwearing || !Camera.main) return;
            var view = Camera.main.transform;
            bubble.SetPositionAndRotation(transform.position + Vector3.up * (BubbleHeight * vehicle.Size) + view.up * BubbleAbove, view.rotation);
            bubble.localScale = Vector3.one * raised;
        }
    }
}
