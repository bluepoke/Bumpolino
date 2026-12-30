using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Holds a huge magnet out in front of the Vehicle, which trembles and draws rings towards it from the one ahead. The
    /// Vehicle itself stretches like rubber while it is pulled, and wobbles when the magnet lets go.
    /// </summary>
    // After the Start Boost, which moves the same parts.
    [DefaultExecutionOrder(11)]
    [RequireComponent(typeof(PowerUps), typeof(Vehicle))]
    public sealed class MagnetLook : MonoBehaviour
    {
        const float SecondsToAppear = 0.15f;
        const float ShakesPerSecond = 11f;
        const float ShakeAngle = 7f;

        const int Rings = 6;
        const int Corners = 28;
        const float RingsPerSecond = 3.5f;

        // m
        const float RadiusAtMagnet = 0.45f;
        const float RadiusAtOther = 1.6f;
        const float HeightAtOther = 0.6f;
        const float Width = 0.25f;

        const float SecondsToStretch = 0.25f;
        const float LongerWhenPulled = 0.24f;
        const float NarrowerWhenPulled = 0.1f;
        const float WobblesPerSecond = 3.5f;
        const float FadingOfWobble = 5f;
        const float SecondsToWobble = 1f;

        [SerializeField, Tooltip("Everything but the wheels")] Transform look;

        [SerializeField, Tooltip("Opens forwards from where it is held")] Transform magnet;
        [SerializeField] Material rings;

        readonly Vector3[] corners = new Vector3[Corners];
        PowerUps powerUps;
        Vehicle vehicle;
        LineRenderer[] shown;
        float size;
        float stretch;
        float stretchAtEnd;
        float secondsSinceEnd = SecondsToWobble;

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            vehicle = GetComponent<Vehicle>();
            magnet.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            size = Mathf.MoveTowards(size, powerUps.State.HasMagnet ? 1f : 0f, Time.deltaTime / SecondsToAppear);
            magnet.gameObject.SetActive(size > 0f);
            var target = powerUps.State.HasMagnet ? powerUps.PulledTo : null;
            Stretch(target);
            ShowRings(target);
            if (size == 0f) return;
            var way = target ? Vector3.ProjectOnPlane(target.transform.position - magnet.position, transform.up) : transform.forward;
            var shake = target ? Mathf.Sin(Time.time * ShakesPerSecond * 2f * Mathf.PI) * ShakeAngle : 0f;
            magnet.rotation = Quaternion.LookRotation(way, transform.up) * Quaternion.Euler(0f, shake, 0f);
            magnet.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, size);
        }

        void Stretch(bool isPulled)
        {
            if (isPulled)
            {
                stretch = stretchAtEnd = Mathf.MoveTowards(stretch, 1f, Time.deltaTime / SecondsToStretch);
                secondsSinceEnd = 0f;
            }
            else if (secondsSinceEnd < SecondsToWobble)
            {
                secondsSinceEnd += Time.deltaTime;
                stretch = secondsSinceEnd < SecondsToWobble
                    ? stretchAtEnd * Mathf.Exp(-FadingOfWobble * secondsSinceEnd) * Mathf.Cos(secondsSinceEnd * WobblesPerSecond * 2f * Mathf.PI) : 0f;
            }
            else return;
            look.localScale = new Vector3(1f - NarrowerWhenPulled * stretch, 1f - NarrowerWhenPulled * stretch, 1f + LongerWhenPulled * stretch);
        }

        void ShowRings(Vehicle target)
        {
            if (shown == null && !target) return;
            shown ??= Effects.CreateLines(transform, "Magnet Ring", Rings, Corners, rings);
            var from = target ? target.transform.position + target.transform.up * HeightAtOther : default;
            var way = target ? magnet.position - from : default;
            for (var i = 0; i < Rings; i++)
            {
                shown[i].enabled = target;
                if (!target) continue;
                // From the other one to the magnet, over and over again.
                var share = Mathf.Repeat((i + Time.time * RingsPerSecond) / Rings, 1f);
                Effects.Circle(corners, from + way * share, Quaternion.LookRotation(way), Mathf.Lerp(RadiusAtOther * target.Size, RadiusAtMagnet * vehicle.Size, share));
                shown[i].SetPositions(corners);
                // Appears and disappears softly.
                shown[i].widthMultiplier = Width * Mathf.Min(1f, 5f * share, 5f * (1f - share));
            }
        }
    }
}
