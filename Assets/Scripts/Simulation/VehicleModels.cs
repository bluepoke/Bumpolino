using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>All Vehicle Models there are, in the order in which Players leaf through them.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Vehicle Models")]
    public sealed class VehicleModels : ScriptableObject
    {
        [SerializeField] VehicleModel[] models;

        public IReadOnlyList<VehicleModel> All => models;

        /// <summary>From 0. By this other PCs know which one is meant.</summary>
        public int NumberOf(VehicleModel model) => Array.IndexOf(models, model);

        /// <summary>The closest one if there is none with this number.</summary>
        public VehicleModel Numbered(int number) => models[Mathf.Clamp(number, 0, models.Length - 1)];

        /// <summary>The one so many further on. After the last one comes the first one again.</summary>
        public VehicleModel After(VehicleModel model, int steps) =>
            models[(Array.IndexOf(models, model) + steps + models.Length) % models.Length];
    }
}
