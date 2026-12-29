using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Something that only shines at night, such as a street lamp, the windows of a house or the headlights of a Vehicle.</summary>
    public sealed class LitAtNight : MonoBehaviour
    {
        [SerializeField, Tooltip("Lights and whatever else is only there at night")] GameObject[] onlyAtNight = { };
        [SerializeField, Tooltip("Has lamps or windows as one of its materials. None if it looks the same by day")] Renderer lamps;
        [SerializeField] Material unlit;
        [SerializeField] Material lit;
        [SerializeField, Range(0f, 1f), Tooltip("Share of all of this kind that shine. Which ones depends on where they stand")] float share = 1f;

        void OnEnable()
        {
            WeatherLook.NightChanged += Show;
            Show();
        }

        void OnDisable() => WeatherLook.NightChanged -= Show;

        void Show()
        {
            var isLit = WeatherLook.IsNight && IsOneOfThem;
            foreach (var thing in onlyAtNight) thing.SetActive(isLit);
            if (!lamps) return;
            var materials = lamps.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
                if (materials[i] == unlit || materials[i] == lit) materials[i] = isLit ? lit : unlit;
            lamps.sharedMaterials = materials;
        }

        /// <summary>The same on every PC and in every Race.</summary>
        bool IsOneOfThem => share >= 1f || Mathf.Repeat(transform.position.x * 0.618f + transform.position.z * 0.377f, 1f) < share;
    }
}
