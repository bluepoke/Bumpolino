using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets small lightning flash at the tip of the pole of an electric Vehicle: some while it stands, more when it
    /// accelerates, a lot with a Turbo or a Start Boost, and a burst at a Bump. Only for the eye.
    /// </summary>
    [RequireComponent(typeof(Vehicle), typeof(BumpCounter), typeof(PowerUps))]
    public sealed class PoleLightning : MonoBehaviour
    {
        const int MostAtOnce = 9;
        const int Corners = 5;

        const float FlashesPerSecondIdle = 3f;
        const float FlashesPerSecondAccelerating = 12f;
        const float FlashesPerSecondBoosted = 55f;
        const float FlashesPerSecondLimping = 1.2f;

        const int FlashesAtBump = 7;
        const float SecondsBetweenBursts = 0.3f;

        const float ShortestSeconds = 0.05f;
        const float LongestSeconds = 0.12f;

        // m
        const float ShortestFlash = 0.45f;
        const float LongestFlash = 0.8f;
        const float Width = 0.08f;
        const float Jaggedness = 0.13f;

        const float LongerWhenBoosted = 1.5f;
        const float ShorterWhenLimping = 0.5f;

        // How lively it is, which decides how loud it crackles.
        const float LivelinessIdle = 0.3f;
        const float LivelinessAccelerating = 0.6f;
        const float LivelinessLimping = 0.12f;

        [SerializeField] Material material;
        [SerializeField, Tooltip("Rises with the front at a Start Boost, and the pole with it")] Transform look;

        readonly Vector3[] corners = new Vector3[Corners];
        readonly float[] secondsLeft = new float[MostAtOnce];
        LineRenderer[] flashes;
        Vehicle vehicle;
        PowerUps powerUps;
        BumpCounter bumps;
        int bumpsSeen;
        float due;
        float secondsSinceBurst = SecondsBetweenBursts;

        /// <summary>From 0 to 1.</summary>
        public float Liveliness { get; private set; }

        bool IsBoosted => vehicle.IsBoosted || powerUps.State.HasTurbo;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            powerUps = GetComponent<PowerUps>();
            bumps = GetComponent<BumpCounter>();
            bumps.HitSomething += Hit;
        }

        void OnDestroy() => bumps.HitSomething -= Hit;

        void LateUpdate()
        {
            for (var i = 0; flashes != null && i < flashes.Length; i++)
            {
                secondsLeft[i] -= Time.deltaTime;
                if (secondsLeft[i] <= 0f) flashes[i].enabled = false;
            }
            secondsSinceBurst += Time.deltaTime;
            // The punch of a Boxing Glove is a Bump too, but nothing hits the Vehicle.
            if (bumps.BumpsSeenHere > bumpsSeen) Burst();
            bumpsSeen = bumps.BumpsSeenHere;
            Liveliness = 0f;
            if (!vehicle.Model.IsElectric || vehicle.IsOut) return;

            var (perSecond, usual) = vehicle.IsLimping ? (FlashesPerSecondLimping, LivelinessLimping)
                : IsBoosted ? (FlashesPerSecondBoosted, 1f)
                : vehicle.WantsToAccelerate && !vehicle.IsDriverless ? (FlashesPerSecondAccelerating, LivelinessAccelerating)
                : (FlashesPerSecondIdle, LivelinessIdle);
            Liveliness = secondsSinceBurst < SecondsBetweenBursts ? 1f : usual;
            for (due += Time.deltaTime * perSecond * Random.Range(0.5f, 1.5f); due >= 1f; due--) Flash();
        }

        void Hit(BumpCounter.Hit hit)
        {
            if (hit.Speed >= BumpRules.WeakestBump && hit.Other && hit.Other.TryGetComponent<Vehicle>(out _)) Burst();
        }

        void Burst()
        {
            if (!vehicle.Model.IsElectric || secondsSinceBurst < SecondsBetweenBursts) return;
            secondsSinceBurst = 0f;
            for (var i = 0; i < FlashesAtBump; i++) Flash();
        }

        /// <summary>None if there are too many already.</summary>
        void Flash()
        {
            flashes ??= CreateFlashes();
            var free = System.Array.FindIndex(flashes, flash => !flash.enabled);
            if (free < 0) return;
            var strength = vehicle.IsLimping ? ShorterWhenLimping : IsBoosted ? LongerWhenBoosted : 1f;
            var way = Random.onUnitSphere;
            // Hardly down, where the pole and the Driver are.
            way.y = Mathf.Abs(way.y) - 0.3f;
            way = way.normalized * (Random.Range(ShortestFlash, LongestFlash) * strength);
            for (var i = 0; i < Corners; i++)
            {
                var share = i / (Corners - 1f);
                corners[i] = vehicle.Model.PoleTip + way * share + (i == 0 ? Vector3.zero : Random.insideUnitSphere * (Jaggedness * strength));
            }
            flashes[free].SetPositions(corners);
            flashes[free].widthMultiplier = Width * vehicle.Size * Mathf.Min(1f, strength + 0.1f);
            flashes[free].enabled = true;
            secondsLeft[free] = Random.Range(ShortestSeconds, LongestSeconds);
        }

        LineRenderer[] CreateFlashes()
        {
            var created = new LineRenderer[MostAtOnce];
            for (var i = 0; i < created.Length; i++)
            {
                var flash = new GameObject("Lightning").AddComponent<LineRenderer>();
                flash.transform.SetParent(look, false);
                flash.useWorldSpace = false;
                flash.positionCount = Corners;
                flash.sharedMaterial = material;
                flash.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.35f);
                flash.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flash.receiveShadows = false;
                flash.enabled = false;
                created[i] = flash;
            }
            return created;
        }
    }
}
