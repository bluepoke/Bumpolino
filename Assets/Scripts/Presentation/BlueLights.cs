using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the blue lights of a Vehicle that has some flash during a Turbo. They swell and fade gently, and one side goes
    /// out while the other lights up, so that together they always shine alike and the picture never flickers.
    /// </summary>
    [RequireComponent(typeof(Vehicle), typeof(PowerUps))]
    public sealed class BlueLights : MonoBehaviour, IRepaints
    {
        // Of each side. More than three flashes a second can cause seizures.
        const float FlashesPerSecond = 1.2f;

        static readonly int ColourId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("On the left, on the right")] Renderer[] sides;
        [SerializeField, Tooltip("Shines as strongly as its colour says")] Material lit;
        [SerializeField] Material unlit;

        Vehicle vehicle;
        PowerUps powerUps;
        MaterialPropertyBlock colour;
        Color brightest;
        Color darkest;
        float seconds;

        IEnumerable<Renderer> IRepaints.Repainted => sides;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            powerUps = GetComponent<PowerUps>();
            colour = new MaterialPropertyBlock();
            brightest = lit.GetColor(ColourId);
            darkest = unlit.GetColor(ColourId);
        }

        void LateUpdate()
        {
            var isFlashing = vehicle.Model.HasBlueLights && powerUps.State.HasTurbo;
            if (!isFlashing && seconds == 0f) return;
            seconds = isFlashing ? seconds + Time.deltaTime : 0f;
            for (var i = 0; i < sides.Length; i++)
            {
                sides[i].sharedMaterial = isFlashing ? lit : unlit;
                colour.SetColor(ColourId, Color.Lerp(darkest, brightest, BrightnessOf(i)));
                sides[i].SetPropertyBlock(isFlashing ? colour : null);
            }
        }

        /// <summary>From 0 to 1, and always 1 for both sides together.</summary>
        float BrightnessOf(int side) => 0.5f - 0.5f * Mathf.Cos((seconds * FlashesPerSecond + side * 0.5f) * 2f * Mathf.PI);
    }
}
