using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the Driver shake a fist out of the side window and swear whenever the Vehicle is Bumped or a tomato has hit the Driver.</summary>
    [RequireComponent(typeof(BumpCounter), typeof(Ejection), typeof(Vehicle))]
    public sealed class SwearingDriver : MonoBehaviour, ITurnsToCamera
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

        // One for each view, because it turns to the camera.
        readonly List<Transform> bubbles = new List<Transform>();
        BumpCounter bumps;
        Ejection ejection;
        Vehicle vehicle;
        int bumpsShown;
        int? tomatoesShown;
        float secondsLeft;

        public bool IsSwearing => secondsLeft > 0f;

        IEnumerable<(Transform, float)> ITurnsToCamera.Signs => bubbles.ConvertAll(shown => (shown, BubbleAbove));

        void Awake()
        {
            bumps = GetComponent<BumpCounter>();
            ejection = GetComponent<Ejection>();
            vehicle = GetComponent<Vehicle>();
            bubbles.Add(bubble);
            // Takes so long the first time that the picture would stand still at the first Bump.
            var text = bubble.GetComponentInChildren<TextMesh>(true);
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
        }

        void LateUpdate()
        {
            secondsLeft = Mathf.Max(0f, secondsLeft - Time.deltaTime);
            if (bumps.BumpsSeenHere != bumpsShown || vehicle.TomatoesTaken != (tomatoesShown ?? vehicle.TomatoesTaken))
                // An arm that is raised already stays up.
                secondsLeft = IsSwearing ? SecondsOfSwearing - SecondsToRaiseArm : SecondsOfSwearing;
            bumpsShown = bumps.BumpsSeenHere;
            tomatoesShown = vehicle.TomatoesTaken;
            if (ejection.State.IsDriverOut || vehicle.IsOut) secondsLeft = 0f;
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

            var views = SplitScreen.Views;
            while (IsSwearing && bubbles.Count < views.Count) bubbles.Add(Instantiate(bubble, bubble.parent));
            for (var i = 0; i < bubbles.Count; i++)
            {
                var isShown = IsSwearing && i < views.Count;
                bubbles[i].gameObject.SetActive(isShown);
                if (isShown) Show(bubbles[i], views[i], raised);
            }
        }

        void Show(Transform shown, PlayerView view, float size)
        {
            if (!view.Camera) return;
            view.Claim(shown.gameObject);
            var camera = view.Camera.transform;
            var place = transform.position + Vector3.up * (BubbleHeight * vehicle.Size);
            var largest = Effects.SizeOfSign(view.Camera, place);
            shown.SetPositionAndRotation(place + camera.up * (BubbleAbove * largest), camera.rotation);
            shown.localScale = Vector3.one * (size * largest);
        }
    }
}
