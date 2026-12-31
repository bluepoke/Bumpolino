using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows that a Vehicle has just swapped places with another one: a stripe in its colour flies in an arc from where it was
    /// to where it is, a ring spreads there, and a sign with two arrows pops up above it. The other one does the same the other
    /// way round.
    /// </summary>
    [RequireComponent(typeof(PowerUps), typeof(Vehicle), typeof(MarkerBearer))]
    public sealed class SwapLook : MonoBehaviour, ITurnsToCamera
    {
        const float SecondsToPop = 0.12f;
        const float DegreesToTurn = 180f;
        const float SecondsToTurn = 0.35f;

        const int PointsOfStripe = 24;
        const float SecondsToArrive = 0.25f;
        const float SecondsOfStripe = 0.7f;
        const float SecondsToSpread = 0.45f;
        const int Corners = 40;

        // m
        const float HeightOfSign = 2.6f;
        const float WidthOfStripe = 0.9f;
        const float WidthOfRing = 0.4f;
        const float SmallestRing = 1.5f;
        const float LargestRing = 4.5f;
        const float HeightOfRing = 0.4f;
        const float LeastHeightOfArc = 1.5f;

        // Shares of the way.
        const float HeightOfArc = 0.12f;
        const float BendOfArc = 0.18f;

        static readonly int ColourId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("Stands upright")] Transform sign;
        [SerializeField, Tooltip("Gets the colour of the Player Marker")] Material stripes;

        readonly Vector3[] points = new Vector3[PointsOfStripe];
        readonly Vector3[] corners = new Vector3[Corners];
        PowerUps powerUps;
        Vehicle vehicle;
        MarkerBearer bearer;
        LineRenderer stripe;
        LineRenderer ring;

        IEnumerable<(Transform, float)> ITurnsToCamera.Signs => new[] { (sign, 0f) };

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            vehicle = GetComponent<Vehicle>();
            bearer = GetComponent<MarkerBearer>();
            sign.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var state = powerUps.State;
            var isShown = state.SecondsLeftOfSwap > 0f;
            var passed = PowerUpRules.SecondsOfSwap - state.SecondsLeftOfSwap;
            sign.gameObject.SetActive(isShown);
            if (isShown && !stripe) CreateLines();
            if (!stripe) return;
            stripe.enabled = isShown && passed < SecondsOfStripe;
            ring.enabled = isShown && passed < SecondsToSpread;
            if (stripe.enabled) ShowStripe(new Vector3(state.SwapFromX, state.SwapFromY, state.SwapFromZ), passed);
            if (ring.enabled) ShowRing(passed / SecondsToSpread);
            if (isShown) ShowSign(passed, state.SecondsLeftOfSwap);
        }

        void CreateLines()
        {
            stripe = Effects.CreateLines(transform, "Swap Stripe", 1, PointsOfStripe, stripes)[0];
            stripe.loop = false;
            ring = Effects.CreateLines(transform, "Swap Ring", 1, Corners, stripes)[0];
            // Pointed where it comes from.
            stripe.widthCurve = AnimationCurve.Linear(0f, 0.15f, 1f, 1f);
            var colour = new MaterialPropertyBlock();
            colour.SetColor(ColourId, bearer.Marker.Colour);
            stripe.SetPropertyBlock(colour);
            ring.SetPropertyBlock(colour);
        }

        void ShowStripe(Vector3 from, float passed)
        {
            var way = transform.position - from;
            var head = Mathf.Clamp01(passed / SecondsToArrive);
            var tail = Mathf.InverseLerp(SecondsToArrive, SecondsOfStripe, passed);
            // Each of the two bends to its own right, so that they don't cover each other.
            var bend = Vector3.up * (LeastHeightOfArc + HeightOfArc * way.magnitude) + Vector3.Cross(Vector3.up, way) * BendOfArc;
            for (var i = 0; i < PointsOfStripe; i++)
            {
                var share = Mathf.Lerp(tail, head, i / (PointsOfStripe - 1f));
                points[i] = from + way * share + bend * (4f * share * (1f - share));
            }
            stripe.SetPositions(points);
            stripe.widthMultiplier = WidthOfStripe;
        }

        void ShowRing(float share)
        {
            // Fast at first.
            var radius = Mathf.Lerp(SmallestRing, LargestRing, 1f - (1f - share) * (1f - share)) * vehicle.Size;
            Effects.Circle(corners, transform.position + Vector3.up * HeightOfRing, Quaternion.LookRotation(Vector3.up), radius);
            ring.SetPositions(corners);
            ring.widthMultiplier = WidthOfRing * Mathf.Min(1f, 2f * (1f - share));
        }

        void ShowSign(float passed, float left)
        {
            // All cameras look down from the same side. Upright, it would look too short from up there.
            var camera = SplitScreen.Views[0].Camera;
            var turned = Quaternion.Euler(0f, 0f, DegreesToTurn * (1f - Mathf.SmoothStep(0f, 1f, passed / SecondsToTurn)));
            sign.SetPositionAndRotation(transform.position + Vector3.up * (HeightOfSign * vehicle.Size), (camera ? camera.transform.rotation : Quaternion.identity) * turned);
            sign.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, Mathf.Min(passed, left) / SecondsToPop);
        }
    }
}
