using System;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>What several effects in the world are drawn with.</summary>
    static class Effects
    {
        const float MetresToFullSign = 24f;

        /// <summary>Raised for every single particle.</summary>
        public static event Action<ParticleSystem, ParticleSystem.EmitParams> LetOut;

        /// <summary>A single particle, which the Highlights hear of.</summary>
        public static void LetOutOne(this ParticleSystem system, ParticleSystem.EmitParams how)
        {
            system.Emit(how, 1);
            LetOut?.Invoke(system, how);
        }

        /// <summary>Closed lines in the world that are hidden at first.</summary>
        public static LineRenderer[] CreateLines(Transform parent, string name, int count, int corners, Material material)
        {
            var lines = new LineRenderer[count];
            for (var i = 0; i < count; i++)
            {
                var line = lines[i] = new GameObject(name).AddComponent<LineRenderer>();
                line.transform.SetParent(parent, false);
                line.useWorldSpace = true;
                line.loop = true;
                line.positionCount = corners;
                line.sharedMaterial = material;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
            }
            return lines;
        }

        /// <summary>Lets a ring spread over the ground, fast at first. It fades towards the end.</summary>
        /// <param name="corners">As many as the ring has. Only used meanwhile.</param>
        /// <param name="from">m from the middle at first.</param>
        /// <param name="to">m from the middle at the end.</param>
        /// <param name="share">Of the way from there to there, by time.</param>
        public static void Spread(LineRenderer ring, Vector3[] corners, Vector3 middle, float from, float to, float width, float share)
        {
            Circle(corners, middle, Quaternion.LookRotation(Vector3.up), Mathf.Lerp(from, to, 1f - (1f - share) * (1f - share)));
            ring.SetPositions(corners);
            ring.widthMultiplier = width * Mathf.Min(1f, 2f * (1f - share));
        }

        /// <summary>Turns something flat to the cameras, which all look from the same side. Upright, it would look too short from high above.</summary>
        /// <param name="turned">How it is turned in the picture.</param>
        public static void FaceCamera(Transform sign, Vector3 place, Quaternion turned)
        {
            var camera = SplitScreen.Views[0].Camera;
            sign.SetPositionAndRotation(place, (camera ? camera.transform.rotation : Quaternion.identity) * turned);
        }

        /// <summary>The same for a sign above a Vehicle, which grows and shrinks.</summary>
        /// <param name="size">From 0 to 1.</param>
        public static void FaceCamera(Transform sign, Vector3 place, Quaternion turned, float size)
        {
            FaceCamera(sign, place, turned);
            sign.localScale = Vector3.one * (size * SizeOfSign(SplitScreen.Views[0].Camera, place));
        }

        /// <summary>How large a sign above a Vehicle may be. From as close as in the Chase View it would hide the road.</summary>
        /// <returns>1 from far away, less the closer it is.</returns>
        public static float SizeOfSign(Camera view, Vector3 place) =>
            ChaseView.IsShown ? Mathf.Clamp01(Vector3.Distance(view.transform.position, place) / MetresToFullSign) : 1f;

        /// <param name="rotation">The circle faces its forward axis.</param>
        public static void Circle(Vector3[] corners, Vector3 middle, Quaternion rotation, float radius)
        {
            for (var i = 0; i < corners.Length; i++)
            {
                var angle = i * 2f * Mathf.PI / corners.Length;
                corners[i] = middle + rotation * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
        }
    }
}
