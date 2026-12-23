using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the Driver shake a fist out of the side window and swear whenever the Vehicle is Bumped.</summary>
    [RequireComponent(typeof(BumpCounter))]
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
        int bumpsSeen;
        float secondsLeft;

        // Bumps from before this Vehicle was seen for the first time are old news.
        void Start()
        {
            bumps = GetComponent<BumpCounter>();
            bumpsSeen = bumps.BumpsTaken;
            Show();
        }

        void LateUpdate()
        {
            secondsLeft = Mathf.Max(0f, secondsLeft - Time.deltaTime);
            if (bumps.BumpsTaken != bumpsSeen) secondsLeft = SecondsOfSwearing;
            bumpsSeen = bumps.BumpsTaken;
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

            bubble.gameObject.SetActive(secondsLeft > 0f);
            if (secondsLeft == 0f || !Camera.main) return;
            var view = Camera.main.transform;
            bubble.SetPositionAndRotation(transform.position + Vector3.up * BubbleHeight + view.up * BubbleAbove, view.rotation);
            bubble.localScale = Vector3.one * raised;
        }
    }
}
