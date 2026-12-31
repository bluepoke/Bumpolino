using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the coloured lights of a Vehicle that has some swell and fade gently, one colour after the other.
    /// Together they always shine alike, so that the picture never flickers.
    /// </summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class ColouredLights : MonoBehaviour, IRepaints
    {
        const float SecondsOfRound = 2.4f;

        // Shares of the colour of their material, which is made for lamps that are further away.
        const float Darkest = 0.2f;
        const float Brightest = 0.55f;

        static readonly int ColourId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("One for each colour, in the order in which they swell")] Renderer[] colours;

        Vehicle vehicle;
        MaterialPropertyBlock colour;
        Color[] brightest;

        IEnumerable<Renderer> IRepaints.Repainted => colours;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            colour = new MaterialPropertyBlock();
            brightest = colours.Select(lights => lights.sharedMaterial.GetColor(ColourId)).ToArray();
        }

        void LateUpdate()
        {
            if (!vehicle.Model.HasColouredLights) return;
            for (var i = 0; i < colours.Length; i++)
            {
                colour.SetColor(ColourId, brightest[i] * BrightnessOf(i));
                colours[i].SetPropertyBlock(colour);
            }
        }

        float BrightnessOf(int number) => Mathf.Lerp(Darkest, Brightest, 0.5f + 0.5f * Mathf.Cos((Time.time / SecondsOfRound - (float)number / colours.Length) * 2f * Mathf.PI));
    }
}
