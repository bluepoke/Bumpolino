using System;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>What several effects in the world are drawn with.</summary>
    static class Effects
    {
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
