using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets a horn that is far too large pop out of the roof of the Vehicle, with rings that spread as far as it scares
    /// others. An exclamation mark jumps out of whoever has taken fright.
    /// </summary>
    [RequireComponent(typeof(PowerUps), typeof(Vehicle))]
    public sealed class ScareHornLook : MonoBehaviour, ITurnsToCamera
    {
        const float ShareToAppear = 0.12f;
        const float ShareToDisappear = 0.2f;
        const float ShareTooLarge = 0.25f;
        const float ShakesPerSecond = 26f;
        const float ShareOfShaking = 0.07f;

        const int Rings = 3;
        const int Corners = 48;
        const float SecondsToSpread = 0.35f;
        const float SecondsBetweenRings = 0.1f;

        // m
        const float Width = 0.45f;
        const float HeightOfRings = 0.4f;
        const float HeightOfMark = 2.2f;

        const float SecondsOfMark = 0.9f;
        const float SecondsToPop = 0.12f;

        [SerializeField, Tooltip("Stands on the roof")] Transform horn;
        [SerializeField] Material rings;
        [SerializeField, Tooltip("Stands upright")] Transform mark;

        readonly Vector3[] corners = new Vector3[Corners];
        PowerUps powerUps;
        Vehicle vehicle;
        LineRenderer[] shown;
        bool wasScared;
        float secondsLeftOfMark;

        IEnumerable<(Transform, float)> ITurnsToCamera.Signs => new[] { (mark, 0f) };

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            vehicle = GetComponent<Vehicle>();
            horn.gameObject.SetActive(false);
            mark.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var left = powerUps.State.SecondsLeftOfHorn;
            var passed = Mathf.Max(0f, PowerUpRules.SecondsOfHorn - left);
            horn.gameObject.SetActive(left > 0f);
            if (left > 0f)
            {
                var share = passed / PowerUpRules.SecondsOfHorn;
                var size = Mathf.Min(1f, share / ShareToAppear, (1f - share) / ShareToDisappear);
                horn.localScale = Vector3.one * (size * (1f + ShareTooLarge * Mathf.Exp(-8f * share) + ShareOfShaking * Mathf.Sin(passed * ShakesPerSecond * 2f * Mathf.PI)));
            }
            ShowRings(left > 0f, passed);
            ShowMark();
        }

        void ShowRings(bool isSounding, float passed)
        {
            if (shown == null && !isSounding) return;
            shown ??= Effects.CreateLines(transform, "Scare Horn Ring", Rings, Corners, rings);
            for (var i = 0; i < Rings; i++)
            {
                var share = (passed - i * SecondsBetweenRings) / SecondsToSpread;
                shown[i].enabled = isSounding && share is > 0f and < 1f;
                if (!shown[i].enabled) continue;
                // Fast at first.
                var radius = PowerUps.ReachOfHorn * (1f - (1f - share) * (1f - share));
                Effects.Circle(corners, transform.position + Vector3.up * HeightOfRings, Quaternion.LookRotation(Vector3.up), radius);
                shown[i].SetPositions(corners);
                shown[i].widthMultiplier = Width * Mathf.Min(1f, 2f * (1f - share));
            }
        }

        void ShowMark()
        {
            var isScared = powerUps.State.IsScared;
            secondsLeftOfMark = isScared && !wasScared && secondsLeftOfMark == 0f ? SecondsOfMark : Mathf.Max(0f, secondsLeftOfMark - Time.deltaTime);
            wasScared = isScared;
            mark.gameObject.SetActive(secondsLeftOfMark > 0f);
            if (secondsLeftOfMark == 0f) return;
            var size = Mathf.Clamp01(Mathf.Min(SecondsOfMark - secondsLeftOfMark, secondsLeftOfMark) / SecondsToPop);
            // All cameras look down from the same side. Upright, it would look too short from up there.
            var camera = SplitScreen.Views[0].Camera;
            mark.SetPositionAndRotation(transform.position + Vector3.up * (HeightOfMark * vehicle.Size), camera ? camera.transform.rotation : Quaternion.identity);
            mark.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, size);
        }
    }
}
