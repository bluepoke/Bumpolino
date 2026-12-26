using System;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A part of the Track, in metres along the road from the start line.</summary>
    [Serializable]
    public struct Stretch
    {
        [Min(0f)] public float from;
        [Min(0f)] public float to;

        /// <summary>0 at the beginning, 1 at the end, outside of that beyond it.</summary>
        public float ShareAt(float metres) => (metres - from) / (to - from);

        public bool Has(float metres) => metres > from && metres < to;
    }

    /// <summary>A rounded hill of the landscape.</summary>
    [Serializable]
    public struct Mound
    {
        [Tooltip("m east and north of the middle of the Track")] public Vector2 centre;
        [Min(1f), Tooltip("m")] public float radius;
        [Tooltip("m")] public float height;
        [Tooltip("The road leads through it rather than over it")] public bool isAboveRoad;

        public float HeightAt(float x, float z)
        {
            var share = Vector2.Distance(centre, new Vector2(x, z)) / radius;
            return share < 1f ? height * (1f + Mathf.Cos(Mathf.PI * share)) / 2f : 0f;
        }
    }

    /// <summary>Road that goes up and down in quick succession.</summary>
    [Serializable]
    public struct Waves
    {
        public Stretch stretch;
        [Tooltip("m from the dips to the crests")] public float height;
        [Min(1)] public int count;

        public float HeightAt(float metres) =>
            stretch.Has(metres) ? height * (1f - Mathf.Cos(2f * Mathf.PI * count * stretch.ShareAt(metres))) / 2f : 0f;
    }

    /// <summary>A rise that ends in a lip, from which Vehicles take off. Behind it the road falls gently, so that they land on a slope.</summary>
    [Serializable]
    public struct Jump
    {
        // How much of it leads up.
        const float ShareUp = 0.44f;

        // m that a fast Vehicle flies.
        const float Flight = 26f;

        public Stretch stretch;
        [Min(0f), Tooltip("m")] public float height;

        /// <summary>m along the road from the start line to where Vehicles take off.</summary>
        public float Lip => Mathf.Lerp(stretch.from, stretch.to, ShareUp);

        /// <summary>Whether fast Vehicles are in the air there.</summary>
        public bool IsFlownOver(float metres) => metres > Lip && metres < Lip + Flight;

        public float HeightAt(float metres)
        {
            if (!stretch.Has(metres)) return 0f;
            var share = stretch.ShareAt(metres);
            // Ever steeper up to the lip.
            if (share < ShareUp) return height * share * share / (ShareUp * ShareUp);
            return height * (1f + Mathf.Cos(Mathf.PI * (share - ShareUp) / (1f - ShareUp))) / 2f;
        }
    }

    /// <summary>A part of the road that leans to one side.</summary>
    [Serializable]
    public struct Banking
    {
        const float MetresToLeanOver = 18f;

        public Stretch stretch;
        [Range(-30f, 30f), Tooltip("Positive raises the right edge, negative the left one")] public float degrees;

        public float DegreesAt(float metres) =>
            degrees * Mathf.SmoothStep(0f, 1f, Mathf.Min(metres - stretch.from, stretch.to - metres) / MetresToLeanOver);
    }
}
